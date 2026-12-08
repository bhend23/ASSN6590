using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The dry fountain that teaches Water. Drawing the rune (default "W", the W-shaped rune carved in
/// the rim) with the wand while
/// standing near the fountain raises On Rune Traced (wire it to the Water SpellSource.Learn),
/// brightens the rune and starts the fountain trickling.
///
/// Hook-up: in WandCaster's "On Gesture Recognized" list add this object > FountainRune.OnGesture (Dynamic).
/// Testing: in Play mode right-click this component and pick "Test: Draw rune".
/// </summary>
public class FountainRune : MonoBehaviour
{
    [SerializeField] private string _gesture = "W";
    [Tooltip("Player head (CenterEyeAnchor). Uses the main camera if empty.")]
    [SerializeField] private Transform _head;
    [Tooltip("How close (metres, on the floor) the player must be to the fountain.")]
    [SerializeField] private float _maxDistance = 3f;

    [Header("Feedback")]
    [SerializeField] private TMP_Text _rune;
    [SerializeField] private Color _litColor = new Color(0.6f, 0.95f, 1f);
    [SerializeField, Range(0f, 1f)] private float _pulse = 0.25f;
    [SerializeField] private float _pulseSpeed = 0.8f;
    [SerializeField] private ParticleSystem[] _trickle;
    [Tooltip("Optional water surface in the basin; it rises from flat.")]
    [SerializeField] private Transform _waterSurface;
    [SerializeField] private float _fillSeconds = 4f;
    [SerializeField] private Light _glow;
    [SerializeField] private float _glowIntensity = 0.8f;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _trickleLoop;

    /// <summary>Wire to the Water SpellSource.Learn.</summary>
    public UnityEvent OnRuneTraced;

    public bool IsTraced { get; private set; }
    private Color _baseColor;
    private Vector3 _waterScale;

    private void Awake()
    {
        if (_rune != null) _baseColor = _rune.color;
        if (_waterSurface != null) { _waterScale = _waterSurface.localScale; _waterSurface.gameObject.SetActive(false); }
        if (_glow != null) _glow.intensity = 0f;
        foreach (var p in _trickle) if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>Wire to WandCaster.OnGestureRecognized (Dynamic string, float).</summary>
    public void OnGesture(string gesture, float probability)
    {
        if (gesture != _gesture || IsTraced) return;
        Transform head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
        if (head != null)
        {
            Vector3 flat = transform.position - head.position; flat.y = 0f;
            if (flat.magnitude > _maxDistance)
            {
                Debug.Log($"[Fountain] Drew {_gesture} {flat.magnitude:0.0} m away - come closer to the fountain.");
                return;
            }
        }
        TraceRune();
    }

    [ContextMenu("Test: Draw rune")]
    public void TraceRune()
    {
        if (IsTraced || !Application.isPlaying) return;
        IsTraced = true;
        Debug.Log("[Fountain] Rune drawn - the fountain flows again.");
        OnRuneTraced?.Invoke();
        StartCoroutine(Flow());
    }

    private IEnumerator Flow()
    {
        foreach (var p in _trickle) if (p != null) p.Play();
        if (_audio != null && _trickleLoop != null) { _audio.clip = _trickleLoop; _audio.loop = true; _audio.Play(); }
        if (_waterSurface != null) _waterSurface.gameObject.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _fillSeconds))
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            if (_waterSurface != null) _waterSurface.localScale = Vector3.Lerp(new Vector3(_waterScale.x * 0.3f, _waterScale.y, _waterScale.z * 0.3f), _waterScale, e);
            if (_rune != null) _rune.color = Color.Lerp(_baseColor, _litColor, e);
            if (_glow != null) _glow.intensity = _glowIntensity * e;
            yield return null;
        }
        // Keep the rune gently pulsing once the water flows.
        while (true)
        {
            float s = 1f - _pulse * 0.5f + Mathf.Sin(Time.time * _pulseSpeed * Mathf.PI * 2f) * _pulse * 0.5f;
            if (_rune != null) { Color c = _litColor * s; c.a = _litColor.a; _rune.color = c; }
            yield return null;
        }
    }
}
