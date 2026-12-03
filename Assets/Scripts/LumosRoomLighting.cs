using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Lighting for the overgrown spell room.
///
/// Edit mode: everything is visible (work lights on, candles lit) so the room can be built.
/// Play: the room starts dark. Only the desk beam is on, the work lights are switched off,
/// the floating candles are unlit and the magic orbs are dull.
/// CastLumos(): the candles light in a wave spreading out from the desk and the orbs wake up.
///
/// Hooking up the wand: call CastLumos() from the spell code, or add OnGesture to
/// WandCaster.OnGestureRecognized in the Inspector (it fires when the gesture name matches
/// _lumosRune). You can also right-click this component and pick "Cast Lumos" while playing.
/// </summary>
public class LumosRoomLighting : MonoBehaviour
{
    [Header("Dark start")]
    [Tooltip("Lights that help while editing. Switched off when Play starts.")]
    [SerializeField] private GameObject[] _workLights;

    [Header("Floating candles")]
    [Tooltip("Parent of the candles. Each candle has a child called 'Flame', and may have a Light.")]
    [SerializeField] private Transform _candleRoot;
    [Tooltip("Where the wave of candles starts (the desk).")]
    [SerializeField] private Transform _cascadeOrigin;
    [Tooltip("How fast the wave spreads, in metres per second.")]
    [SerializeField] private float _cascadeSpeed = 2.5f;
    [Tooltip("How long one candle takes to flare up.")]
    [SerializeField] private float _igniteSeconds = 0.5f;

    [Header("Magic that wakes up with Lumos")]
    [SerializeField] private Renderer[] _glowRenderers;
    [SerializeField] private Material _dullMaterial;
    [SerializeField] private Material _glowMaterial;

    [Header("Spell hook")]
    [Tooltip("Gesture name that casts Lumos when OnGesture is wired to the WandCaster.")]
    [SerializeField] private string _lumosRune = "L";

    public UnityEvent OnLumos;
    public bool IsLit { get; private set; }

    private class Candle
    {
        public Transform Flame;
        public Vector3 FlameScale;
        public Light Light;
        public float LightIntensity;
        public LightFlicker Flicker;
        public float Distance;
    }

    private readonly List<Candle> _candles = new List<Candle>();

    private void Awake()
    {
        if (_candleRoot == null) return;
        Vector3 origin = _cascadeOrigin != null ? _cascadeOrigin.position : transform.position;
        foreach (Transform c in _candleRoot)
        {
            var candle = new Candle { Flame = c.Find("Flame"), Light = c.GetComponentInChildren<Light>(true) };
            if (candle.Flame != null) candle.FlameScale = candle.Flame.localScale;
            if (candle.Light != null)
            {
                candle.LightIntensity = candle.Light.intensity;
                candle.Flicker = candle.Light.GetComponent<LightFlicker>();
            }
            candle.Distance = Vector3.Distance(origin, c.position);
            _candles.Add(candle);
        }
        _candles.Sort((a, b) => a.Distance.CompareTo(b.Distance));
    }

    private void Start()
    {
        SetDark();
    }

    /// <summary>Puts the room into its dark starting state.</summary>
    public void SetDark()
    {
        IsLit = false;
        StopAllCoroutines();
        foreach (var w in _workLights) if (w != null) w.SetActive(false);
        foreach (var c in _candles)
        {
            if (c.Flame != null) c.Flame.gameObject.SetActive(false);
            if (c.Flicker != null) c.Flicker.enabled = false;
            if (c.Light != null) { c.Light.intensity = 0f; c.Light.enabled = false; }
        }
        SetGlow(false);
    }

    /// <summary>Lights the room: candles flare up in a wave from the desk.</summary>
    [ContextMenu("Cast Lumos")]
    public void CastLumos()
    {
        if (IsLit || !Application.isPlaying) return;
        IsLit = true;
        SetGlow(true);
        foreach (var c in _candles) StartCoroutine(Ignite(c, c.Distance / Mathf.Max(0.01f, _cascadeSpeed)));
        OnLumos?.Invoke();
    }

    /// <summary>Wire to WandCaster.OnGestureRecognized; casts Lumos when the Lumos rune is drawn.</summary>
    public void OnGesture(string gesture, float probability)
    {
        if (gesture == _lumosRune) CastLumos();
    }

    private IEnumerator Ignite(Candle c, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (c.Flame != null) { c.Flame.gameObject.SetActive(true); c.Flame.localScale = Vector3.zero; }
        if (c.Light != null) c.Light.enabled = true;

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _igniteSeconds))
        {
            // Overshoot a little so each candle "pops" alight.
            float k = 1f + Mathf.Sin(t * Mathf.PI) * 0.4f;
            if (c.Flame != null) c.Flame.localScale = c.FlameScale * t * k;
            if (c.Light != null) c.Light.intensity = c.LightIntensity * t * k;
            yield return null;
        }

        if (c.Flame != null) c.Flame.localScale = c.FlameScale;
        if (c.Light != null) c.Light.intensity = c.LightIntensity;
        if (c.Flicker != null) c.Flicker.enabled = true;
    }

    private void SetGlow(bool on)
    {
        var m = on ? _glowMaterial : _dullMaterial;
        if (m == null) return;
        foreach (var r in _glowRenderers) if (r != null) r.sharedMaterial = m;
    }
}
