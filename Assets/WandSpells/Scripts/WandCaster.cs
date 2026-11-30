using System.Collections;
using System.Collections.Generic;
using System.IO;
using MiVRy;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Networking;

/// <summary>
/// Lets the wand draw runes. Hold the index trigger of the wand hand to start tracking the tip
/// (the controller vibrates and a glowing trail is drawn); release to end the stroke and run
/// it through MiVRy gesture recognition. A recognised F rune loads a fireball: the wand tip
/// glows red and the SpellVoiceListener starts listening; saying "ignis" shoots it.
/// Enabled by WandReward once the wand is locked to a hand.
/// </summary>
public class WandCaster : MonoBehaviour
{
    [Header("Wand")]
    [Tooltip("The tip of the wand; this point is what gets tracked.")]
    [SerializeField] private Transform _tip;
    [Tooltip("Player head (CenterEyeAnchor).")]
    [SerializeField] private Transform _head;
    public OVRInput.Controller Controller = OVRInput.Controller.RTouch;

    [Header("Gestures")]
    [Tooltip("Gesture database, relative to StreamingAssets.")]
    [SerializeField] private string _gestureFile = "WandGestures.dat";
    [Tooltip("Minimum MiVRy probability (0-1) the best gesture needs to count. (MiVRy's similarity\n" +
             "score sits around 0.7 for every gesture, so probability is the useful signal.)")]
    [SerializeField, Range(0f, 1f)] private float _minProbability = 0.4f;
    [Tooltip("Gesture names that load the fireball.")]
    [SerializeField] private string[] _fireballRunes = { "F" };
    [SerializeField] private float _triggerDown = 0.55f;
    [SerializeField] private float _triggerUp = 0.35f;

    [Header("Drawing feedback")]
    [SerializeField] private LineRenderer _trail;
    [SerializeField] private float _trailFadeSeconds = 0.6f;
    [SerializeField] private float _minPointSpacing = 0.005f;
    [SerializeField, Range(0f, 1f)] private float _drawHapticAmplitude = 0.25f;
    [SerializeField, Range(0f, 1f)] private float _drawHapticFrequency = 0.4f;

    [Header("Spells")]
    [SerializeField] private Fireball _fireballPrefab;
    [SerializeField] private float _fireballSpeed = 6f;
    [Tooltip("Red glow at the wand tip, shown while a fireball is loaded.")]
    [SerializeField] private GameObject _loadedGlow;
    [Tooltip("Listens for the spoken word that releases the loaded spell.")]
    [SerializeField] private SpellVoiceListener _voice;

    /// <summary>Raised with the recognised gesture name and its probability.</summary>
    public UnityEvent<string, float> OnGestureRecognized;

    public bool IsDrawing { get; private set; }
    public bool IsReady { get; private set; }
    /// <summary>True while a fireball is loaded and waiting for the incantation.</summary>
    public bool IsLoaded { get; private set; }
    public string LastGesture { get; private set; } = "";
    public float LastProbability { get; private set; }

    private GestureRecognition _gr;
    private readonly List<Vector3> _points = new List<Vector3>();
    private Coroutine _fade;

    private void Awake()
    {
        _gr = new GestureRecognition();
        // Gestures are relative to where the player is facing (yaw) but not head tilt.
        _gr.frameOfReferenceY = GestureRecognition.FrameOfReference.Head;
        _gr.frameOfReferenceX = GestureRecognition.FrameOfReference.World;
        _gr.frameOfReferenceZ = GestureRecognition.FrameOfReference.World;
        StartCoroutine(LoadGestures());
        if (_trail != null) { _trail.positionCount = 0; _trail.useWorldSpace = true; }
        if (_loadedGlow != null) _loadedGlow.SetActive(false);
    }

    private IEnumerator LoadGestures()
    {
        string path = Path.Combine(Application.streamingAssetsPath, _gestureFile);
        int ret;
        if (path.Contains("://") || path.Contains(":///"))
        {
            // Android: StreamingAssets lives inside the APK, so read it as bytes.
            using (var req = UnityWebRequest.Get(path))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[Wand] Could not read gesture file {path}: {req.error}");
                    yield break;
                }
                ret = _gr.loadFromBuffer(req.downloadHandler.data);
            }
        }
        else
        {
            ret = _gr.loadFromFile(path);
        }

        if (ret != 0)
        {
            Debug.LogError($"[Wand] Failed to load gestures from {path}: {GestureRecognition.getErrorMessage(ret)}");
            yield break;
        }
        IsReady = true;
        Debug.Log($"[Wand] Loaded {_gr.numberOfGestures()} gestures from {path}.");
    }

    private void OnEnable()
    {
        if (_voice != null) _voice.OnIncantation.AddListener(HandleIncantation);
    }

    private void OnDisable()
    {
        if (_voice != null) _voice.OnIncantation.RemoveListener(HandleIncantation);
        if (IsDrawing) { _gr?.cancelStroke(); IsDrawing = false; }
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
        if (_fade != null) { StopCoroutine(_fade); _fade = null; }
        if (_trail != null) { _trail.positionCount = 0; SetTrailAlpha(1f); }

        if (IsReady) _gr.startStroke(_head.position, _head.rotation);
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
        // Only feed points once the tip has actually moved: pauses (holding still before or
        // during a stroke) would otherwise pile up samples and distort the shape for MiVRy.
        if (!force && _points.Count > 0 && Vector3.Distance(_points[_points.Count - 1], p) < _minPointSpacing) return;
        if (IsReady) _gr.contdStroke(p);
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
        if (_trail != null) _fade = StartCoroutine(FadeTrail());
        if (!IsReady) return;

        int count = _gr.numberOfGestures();
        var probabilities = new double[count];
        var similarities = new double[count];
        int id = _gr.endStrokeAndGetAllProbabilitiesAndSimilarities(ref probabilities, ref similarities);
        if (id < 0)
        {
            Debug.Log($"[Wand] Stroke not recognised ({GestureRecognition.getErrorMessage(id)}).");
            return;
        }

        string gesture = _gr.getGestureName(id);
        float probability = (float)probabilities[id];
        LastGesture = gesture;
        LastProbability = probability;
        Debug.Log($"[Wand] Drew '{gesture}' (probability {probability:0.00}, {_points.Count} pts).");
        if (probability < _minProbability) return;

        OnGestureRecognized?.Invoke(gesture, probability);
        if (System.Array.IndexOf(_fireballRunes, gesture) >= 0) LoadFireball();
    }

    /// <summary>Arms the fireball: tip glows and the mic listens for "ignis".</summary>
    public void LoadFireball()
    {
        if (IsLoaded) return;
        IsLoaded = true;
        if (_loadedGlow != null) _loadedGlow.SetActive(true);
        if (_voice != null) _voice.StartListening();
        OVRInput.SetControllerVibration(0.8f, 0.5f, Controller);
        StartCoroutine(StopHapticAfter(0.1f));
        Debug.Log("[Wand] Fireball loaded - say \"ignis\" to cast.");
    }

    private void HandleIncantation(string heard)
    {
        if (!IsLoaded) return;
        CastFireball();
    }

    private void CastFireball()
    {
        IsLoaded = false;
        if (_loadedGlow != null) _loadedGlow.SetActive(false);
        if (_voice != null) _voice.StopListening();
        if (_fireballPrefab == null) return;
        Vector3 dir = _tip.forward;
        Fireball fb = Instantiate(_fireballPrefab, _tip.position + dir * 0.25f, Quaternion.LookRotation(dir));
        fb.Launch(dir * _fireballSpeed, transform.root);
        OVRInput.SetControllerVibration(1f, 1f, Controller);
        StartCoroutine(StopHapticAfter(0.15f));
    }

    private IEnumerator StopHapticAfter(float s)
    {
        yield return new WaitForSeconds(s);
        if (!IsDrawing) OVRInput.SetControllerVibration(0f, 0f, Controller);
    }

    private IEnumerator FadeTrail()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _trailFadeSeconds))
        {
            SetTrailAlpha(1f - t);
            yield return null;
        }
        _trail.positionCount = 0;
        _fade = null;
    }

    private void SetTrailAlpha(float a)
    {
        Color s = _trail.startColor, e = _trail.endColor;
        s.a = a; e.a = a;
        _trail.startColor = s; _trail.endColor = e;
    }
}
