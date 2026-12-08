using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The cold fireplace that teaches Ignis.
///
/// Play starts with the fireplace cold and the rune hidden. ShowRune() (wired to the room's
/// LumosRoomLighting.OnLumos) waits for the candle cascade to finish, then fades in the glowing
/// F rune and the word "Ignis". Light() (wired to this fireplace's FireReactor.OnHitByFire)
/// hides the rune, starts the fire and brings up a warm flickering light, then raises OnLit.
/// Fire that hits before the rune has appeared is ignored, so the player always sees the
/// rune first.
///
/// Learning Ignis: while the rune is showing, drawing it with the wand (OnGesture, wired to
/// WandCaster.OnGestureRecognized, like ChalkboardRune) raises OnRuneTraced once; that is wired
/// to SpellSource_Ignis.Learn.
///
/// Testing: right-click while playing and pick "Test: Show rune" / "Test: Trace rune".
/// </summary>
public class IgnisFireplace : MonoBehaviour
{
    [Header("Rune")]
    [Tooltip("Parent of the rune visuals. Hidden until ShowRune().")]
    [SerializeField] private GameObject _rune;
    [Tooltip("Texts that fade in and out (the F and the word Ignis).")]
    [SerializeField] private TMP_Text[] _runeTexts;
    [Tooltip("Optional soft light that glows with the rune.")]
    [SerializeField] private Light _runeLight;
    [Tooltip("Wait after Lumos is cast before the rune appears, so the candle wave finishes first.")]
    [SerializeField] private float _runeDelay = 4f;
    [SerializeField] private float _runeFadeSeconds = 1.5f;
    [Tooltip("Once shown, the rune gently pulses (glow light and size) to catch the eye. 0 = off.")]
    [SerializeField, Range(0f, 1f)] private float _runePulse = 0.35f;
    [Tooltip("Pulses per second.")]
    [SerializeField] private float _runePulseSpeed = 0.8f;
    [Tooltip("Gesture name (from the wand's gesture file) that traces the rune.")]
    [SerializeField] private string _gesture = "F";

    [Header("Fire")]
    [Tooltip("Fire particles. Kept inactive until the fireplace is lit.")]
    [SerializeField] private GameObject _fire;
    [Tooltip("Warm light of the fire. Its Inspector intensity is the lit brightness.")]
    [SerializeField] private Light _fireLight;
    [SerializeField] private float _lightUpSeconds = 1f;

    public UnityEvent OnRuneShown;
    public UnityEvent OnLit;
    [Tooltip("Raised once when the rune is drawn while showing. Wire to SpellSource_Ignis.Learn.")]
    public UnityEvent OnRuneTraced;

    public bool IsRuneShown { get; private set; }
    public bool IsRuneTraced { get; private set; }
    public bool IsLit { get; private set; }

    private float _runeLightIntensity;
    private float _fireLightIntensity;
    private LightFlicker _flicker;
    private Coroutine _runeRoutine;
    private bool _pulsing;
    private float _pulseStart;
    private Vector3 _runeScale = Vector3.one;

    private void Awake()
    {
        if (_rune != null) _runeScale = _rune.transform.localScale;
        if (_runeLight != null) _runeLightIntensity = _runeLight.intensity;
        if (_fireLight != null)
        {
            _fireLightIntensity = _fireLight.intensity;
            _flicker = _fireLight.GetComponent<LightFlicker>();
        }
    }

    private void Start()
    {
        if (_rune != null) _rune.SetActive(false);
        SetRuneAlpha(0f);
        if (_fire != null) _fire.SetActive(false);
        if (_flicker != null) _flicker.enabled = false;
        if (_fireLight != null) { _fireLight.intensity = 0f; _fireLight.enabled = false; }
    }

    /// <summary>Wire to LumosRoomLighting.OnLumos. Fades the rune in after the delay.</summary>
    public void ShowRune()
    {
        if (IsRuneShown || IsLit || _runeRoutine != null) return;
        _runeRoutine = StartCoroutine(RuneIn());
    }

    /// <summary>Wire to WandCaster.OnGestureRecognized (dynamic).</summary>
    public void OnGesture(string gesture, float probability)
    {
        if (gesture == _gesture) TraceRune();
    }

    /// <summary>The player drew the rune. Ignored unless the rune is showing; only counts once.</summary>
    [ContextMenu("Test: Trace rune")]
    public void TraceRune()
    {
        if (!IsRuneShown || IsRuneTraced) return;
        IsRuneTraced = true;
        Debug.Log("[Fireplace] Rune traced.");
        if (_runeLight != null) StartCoroutine(TraceFlash());
        OnRuneTraced?.Invoke();
    }

    // A quick bright flare of the rune glow, so the player sees the drawing worked.
    private IEnumerator TraceFlash()
    {
        bool wasPulsing = _pulsing;
        _pulsing = false;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            if (IsLit) yield break;
            _runeLight.intensity = _runeLightIntensity * (1f + 2.5f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        if (!IsLit) { _runeLight.intensity = _runeLightIntensity; _pulsing = wasPulsing; _pulseStart = Time.time; }
    }

    [ContextMenu("Test: Show rune")]
    private void TestShowRune()
    {
        if (!Application.isPlaying) { Debug.Log("[Fireplace] Enter Play mode first."); return; }
        ShowRune();
    }

    /// <summary>Wire to this fireplace's FireReactor.OnHitByFire.</summary>
    public void Light()
    {
        if (IsLit) return;
        if (!IsRuneShown)
        {
            Debug.Log("[Fireplace] Hit by fire before the rune appeared - ignored.");
            return;
        }
        IsLit = true;
        _pulsing = false;
        if (_rune != null) _rune.transform.localScale = _runeScale;
        if (_runeRoutine != null) { StopCoroutine(_runeRoutine); _runeRoutine = null; }
        StartCoroutine(LightUp());
        Debug.Log("[Fireplace] Lit.");
        OnLit?.Invoke();
    }

    private IEnumerator RuneIn()
    {
        yield return new WaitForSeconds(_runeDelay);
        if (_rune != null) _rune.SetActive(true);
        IsRuneShown = true;
        OnRuneShown?.Invoke();
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _runeFadeSeconds))
        {
            SetRuneAlpha(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        SetRuneAlpha(1f);
        _runeRoutine = null;
        _pulsing = true;
        _pulseStart = Time.time;
    }

    private void Update()
    {
        if (!_pulsing || _runePulse <= 0f) return;
        // 0..1..0, starting at 0 so the pulse picks up smoothly from the end of the fade.
        float k = 0.5f - 0.5f * Mathf.Cos((Time.time - _pulseStart) * _runePulseSpeed * 2f * Mathf.PI);
        if (_runeLight != null) _runeLight.intensity = _runeLightIntensity * (1f + k * _runePulse * 1.5f);
        if (_rune != null) _rune.transform.localScale = _runeScale * (1f + k * _runePulse * 0.15f);
    }

    private IEnumerator LightUp()
    {
        if (_fire != null) _fire.SetActive(true);
        if (_fireLight != null) _fireLight.enabled = true;

        float startAlpha = _runeTexts != null && _runeTexts.Length > 0 && _runeTexts[0] != null ? _runeTexts[0].alpha : 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _lightUpSeconds))
        {
            SetRuneAlpha(startAlpha * (1f - t));
            if (_fireLight != null) _fireLight.intensity = _fireLightIntensity * t;
            yield return null;
        }
        SetRuneAlpha(0f);
        if (_rune != null) _rune.SetActive(false);
        if (_fireLight != null) _fireLight.intensity = _fireLightIntensity;
        if (_flicker != null) _flicker.enabled = true;
    }

    private void SetRuneAlpha(float a)
    {
        if (_runeTexts != null)
            foreach (var t in _runeTexts) if (t != null) t.alpha = a;
        if (_runeLight != null)
        {
            _runeLight.intensity = _runeLightIntensity * a;
            _runeLight.enabled = a > 0f;
        }
    }
}
