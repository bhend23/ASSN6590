using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Lets the wand draw runes. Hold the index trigger of the wand hand to start tracking the tip
/// (the controller vibrates and a glowing trail is drawn); release to end the stroke and match it
/// against the known runes (RuneRecognizer / RuneShapes).
///
/// A recognised stroke is announced twice, in this order:
///   1. RuneDrawn (C# event) - the SpellCaster listens here, so it checks whether the spell is
///      learned BEFORE anything else reacts. That way the first F drawn at the fireplace only
///      teaches Ignis instead of also loading a fireball.
///   2. OnGestureRecognized (Inspector event) - places that teach a spell by drawing its rune
///      (fireplace, chalkboard, fountain) listen here.
///
/// What the spells do lives in SpellCaster. This component also owns the wand's spell effects:
/// the glow at the tip (SetGlow) and the fireball (ShootFireball).
/// Enabled by WandReward once the wand is locked to a hand. Only the wand hand's trigger is used,
/// so the left controller's X / Y stay free for the spellbook.
/// </summary>
public class WandCaster : MonoBehaviour
{
    [Header("Wand")]
    [Tooltip("The tip of the wand; this point is what gets tracked.")]
    [SerializeField] private Transform _tip;
    [Tooltip("Player head (CenterEyeAnchor).")]
    [SerializeField] private Transform _head;
    public OVRInput.Controller Controller = OVRInput.Controller.RTouch;

    [Header("Recognition")]
    [SerializeField] private RuneRecognizer.Settings _recognition = new RuneRecognizer.Settings();
    [SerializeField] private float _triggerDown = 0.55f;
    [SerializeField] private float _triggerUp = 0.35f;

    [Header("Drawing feedback")]
    [SerializeField] private LineRenderer _trail;
    [SerializeField] private float _trailFadeSeconds = 0.6f;
    [SerializeField] private float _minPointSpacing = 0.005f;
    [SerializeField, Range(0f, 1f)] private float _drawHapticAmplitude = 0.25f;
    [SerializeField, Range(0f, 1f)] private float _drawHapticFrequency = 0.4f;
    [Tooltip("Trail colour flash when a stroke isn't recognised as a rune.")]
    [SerializeField] private Color _rejectedTrailColor = new Color(0.55f, 0.55f, 0.6f, 1f);

    [Header("Spell effects")]
    [SerializeField] private Fireball _fireballPrefab;
    [SerializeField] private float _fireballSpeed = 6f;
    [Tooltip("Glow at the wand tip, shown while a spell is loaded. Tinted per spell by SetGlow.")]
    [SerializeField] private GameObject _loadedGlow;

    /// <summary>Raised first, with the rune name and confidence (0-1). Used by SpellCaster.</summary>
    public event Action<string, float> RuneDrawn;

    /// <summary>Raised second with the recognised rune name and its confidence (0-1).</summary>
    public UnityEvent<string, float> OnGestureRecognized;

    public bool IsDrawing { get; private set; }
    public bool IsReady => _recognizer != null;
    /// <summary>True while the tip glows (a spell is loaded and waiting for its word, or being aimed).</summary>
    public bool IsLoaded { get; private set; }
    public string LastGesture { get; private set; } = "";
    public float LastProbability { get; private set; }
    public Transform Tip => _tip;
    public Transform Head => _head;

    private RuneRecognizer _recognizer;
    private readonly List<Vector3> _points = new List<Vector3>();
    private Vector3 _strokeHeadPos;
    private Quaternion _strokeHeadRot;
    private Coroutine _fade;
    private Color _trailStart, _trailEnd;

    private Light _glowLight;
    private ParticleSystem[] _glowParticles;
    private Renderer[] _glowRenderers;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        // Building the templates is the "training"; it takes a few milliseconds.
        _recognizer = new RuneRecognizer(_recognition);
        Debug.Log($"[Wand] Rune recognizer ready ({_recognizer.TemplateCount} templates).");
        if (_trail != null)
        {
            _trail.positionCount = 0;
            _trail.useWorldSpace = true;
            _trailStart = _trail.startColor;
            _trailEnd = _trail.endColor;
        }
        if (_loadedGlow != null)
        {
            _glowLight = _loadedGlow.GetComponentInChildren<Light>(true);
            _glowParticles = _loadedGlow.GetComponentsInChildren<ParticleSystem>(true);
            var all = _loadedGlow.GetComponentsInChildren<Renderer>(true);
            var meshes = new List<Renderer>();
            foreach (var r in all) if (!(r is ParticleSystemRenderer)) meshes.Add(r);
            _glowRenderers = meshes.ToArray();
            _loadedGlow.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (IsDrawing) IsDrawing = false;
        OVRInput.SetControllerVibration(0f, 0f, Controller);
    }

    private void Update()
    {
        float trigger = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, Controller);

        if (!IsDrawing && trigger >= _triggerDown) BeginStroke();
        else if (IsDrawing && trigger <= _triggerUp) EndStroke();
        else if (IsDrawing) ContinueStroke();
    }

    private void BeginStroke()
    {
        IsDrawing = true;
        _points.Clear();
        _strokeHeadPos = _head.position;
        _strokeHeadRot = _head.rotation;
        if (_fade != null) { StopCoroutine(_fade); _fade = null; }
        if (_trail != null) { _trail.positionCount = 0; SetTrailColor(_trailStart, _trailEnd, 1f); }
        AddPoint(_tip.position, force: true);
    }

    private void ContinueStroke()
    {
        // Re-sent every frame: OVR vibration stops by itself after ~2s otherwise.
        OVRInput.SetControllerVibration(_drawHapticFrequency, _drawHapticAmplitude, Controller);
        AddPoint(_tip.position, force: false);
    }

    private void AddPoint(Vector3 p, bool force)
    {
        // Only keep points once the tip has actually moved, so pauses don't pile up samples.
        if (!force && _points.Count > 0 && Vector3.Distance(_points[_points.Count - 1], p) < _minPointSpacing) return;
        _points.Add(p);
        if (_trail != null)
        {
            _trail.positionCount = _points.Count;
            _trail.SetPosition(_points.Count - 1, p);
        }
    }

    private void EndStroke()
    {
        IsDrawing = false;
        OVRInput.SetControllerVibration(0f, 0f, Controller);
        var result = _recognizer.Recognize(_points, _strokeHeadPos, _strokeHeadRot);
        if (_trail != null)
        {
            if (!result.Accepted) SetTrailColor(_rejectedTrailColor, _rejectedTrailColor, 1f);
            _fade = StartCoroutine(FadeTrail());
        }

        if (string.IsNullOrEmpty(result.Gesture))
        {
            Debug.Log($"[Wand] Stroke too short to be a rune ({_points.Count} pts).");
            return;
        }
        LastGesture = result.Gesture;
        LastProbability = result.Confidence;
        Debug.Log($"[Wand] Drew '{result.Gesture}' (distance {result.Distance:0.000}, runner-up '{result.RunnerUp}' " +
                  $"{result.RunnerUpDistance:0.000}, confidence {result.Confidence:0.00}){(result.Accepted ? "" : " - rejected")}.");
        if (!result.Accepted) return;

        RuneDrawn?.Invoke(result.Gesture, result.Confidence);
        OnGestureRecognized?.Invoke(result.Gesture, result.Confidence);
    }

    /// <summary>Feeds a rune as if it had been drawn (testing without a headset).</summary>
    public void SimulateRune(string gesture)
    {
        LastGesture = gesture;
        LastProbability = 1f;
        Debug.Log($"[Wand] (test) Drew '{gesture}'.");
        RuneDrawn?.Invoke(gesture, 1f);
        OnGestureRecognized?.Invoke(gesture, 1f);
    }

    // ---- Spell effects ----

    /// <summary>Shows (tinted) or hides the glow at the wand tip.</summary>
    public void SetGlow(bool on, Color color, string spell = null)
    {
        IsLoaded = on;
        // With spell trails available, the element trail replaces the glowing ball at the tip.
        var vfx = SpellVfx.Main;
        bool useTrail = vfx != null && spell != null;
        if (vfx != null) { if (on && useTrail) vfx.ShowTip(spell); else vfx.HideTip(); }
        if (_glowRenderers != null) foreach (var r in _glowRenderers) r.enabled = !useTrail;
        if (_loadedGlow == null) return;
        if (on)
        {
            if (_glowLight != null) _glowLight.color = color;
            foreach (var ps in _glowParticles)
            {
                var main = ps.main;
                main.startColor = color;
            }
            foreach (var r in _glowRenderers)
            {
                var m = r.material; // per-wand copy
                if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
                if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
                if (m.HasProperty(EmissionId)) m.SetColor(EmissionId, color * 2f);
            }
        }
        _loadedGlow.SetActive(on);
    }

    /// <summary>A short buzz on the wand hand.</summary>
    public void Buzz(float frequency, float amplitude, float seconds)
    {
        OVRInput.SetControllerVibration(frequency, amplitude, Controller);
        StartCoroutine(StopHapticAfter(seconds));
    }

    /// <summary>Shoots a fireball out of the tip.</summary>
    public void ShootFireball()
    {
        if (_fireballPrefab == null || _tip == null) return;
        Vector3 dir = _tip.forward;
        Fireball fb = Instantiate(_fireballPrefab, _tip.position + dir * 0.25f, Quaternion.LookRotation(dir));
        fb.Launch(dir * _fireballSpeed, transform.root);
        if (SpellVfx.Main != null) SpellVfx.Main.Attach("Ignis", fb.transform);
        Buzz(1f, 1f, 0.15f);
    }

    private IEnumerator StopHapticAfter(float s)
    {
        yield return new WaitForSeconds(s);
        if (!IsDrawing) OVRInput.SetControllerVibration(0f, 0f, Controller);
    }

    private IEnumerator FadeTrail()
    {
        Color s = _trail.startColor, e = _trail.endColor;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _trailFadeSeconds))
        {
            SetTrailColor(s, e, 1f - t);
            yield return null;
        }
        _trail.positionCount = 0;
        SetTrailColor(_trailStart, _trailEnd, 1f);
        _fade = null;
    }

    private void SetTrailColor(Color s, Color e, float a)
    {
        s.a *= a; e.a *= a;
        _trail.startColor = s; _trail.endColor = e;
    }
}
