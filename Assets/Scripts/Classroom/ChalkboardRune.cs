using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The classroom chalkboard that teaches Levitate.
///
/// ShowRune() (wired to the classroom's LumosRoomLighting.OnLumos) waits until the candle
/// cascade has finished, then the V rune and the word "Levitate" glow onto the board and
/// gently pulse. OnGesture() (wired to WandCaster.OnGestureRecognized) listens for the V rune:
/// drawing it while the rune is showing raises OnRuneTraced (wire it to a SpellSource.Learn).
/// Drawing V before the rune has appeared, or again after it was learned, is ignored.
/// </summary>
public class ChalkboardRune : MonoBehaviour
{
    [Header("Rune")]
    [Tooltip("Parent of the rune visuals. Hidden until ShowRune().")]
    [SerializeField] private GameObject _rune;
    [Tooltip("Texts that fade in (the V and the word Levitate).")]
    [SerializeField] private TMP_Text[] _runeTexts;
    [Tooltip("Optional soft light that glows with the rune.")]
    [SerializeField] private Light _runeLight;
    [Tooltip("Gesture name the player must draw.")]
    [SerializeField] private string _gesture = "V";

    [Header("Timing")]
    [Tooltip("The classroom's floating candles (LumosRoomLighting's Candle Root). The rune waits until every candle flame is lit.")]
    [SerializeField] private Transform _candleRoot;
    [Tooltip("Extra pause after the last candle lights (it takes about 0.5 s to flare up).")]
    [SerializeField] private float _settleSeconds = 0.8f;
    [Tooltip("Give up waiting for the candles after this long and show the rune anyway.")]
    [SerializeField] private float _maxWaitSeconds = 15f;
    [SerializeField] private float _fadeSeconds = 1.5f;

    [Header("Pulse")]
    [SerializeField, Range(0f, 1f)] private float _pulse = 0.3f;
    [SerializeField] private float _pulseSpeed = 0.7f;
    [Tooltip("Brightness the rune settles to once the spell is learned.")]
    [SerializeField, Range(0f, 1f)] private float _learnedAlpha = 0.45f;

    public UnityEvent OnRuneShown;
    /// <summary>The player drew the rune while it was showing. Wire to SpellSource.Learn.</summary>
    public UnityEvent OnRuneTraced;

    public bool IsRuneShown { get; private set; }
    public bool IsTraced { get; private set; }

    private Coroutine _routine;
    private float _runeLightIntensity;
    private Vector3 _runeScale = Vector3.one;
    private bool _pulsing;
    private float _pulseStart;

    private void Awake()
    {
        if (_rune != null) _runeScale = _rune.transform.localScale;
        if (_runeLight != null) _runeLightIntensity = _runeLight.intensity;
    }

    private void Start()
    {
        if (_rune != null) _rune.SetActive(false);
        SetAlpha(0f);
    }

    /// <summary>Wire to LumosRoomLighting.OnLumos.</summary>
    public void ShowRune()
    {
        if (IsRuneShown || _routine != null) return;
        _routine = StartCoroutine(RuneIn());
    }

    /// <summary>Wire to WandCaster.OnGestureRecognized (Dynamic string, float).</summary>
    public void OnGesture(string gesture, float probability)
    {
        if (gesture == _gesture) TraceRune();
    }

    /// <summary>The player drew the rune.</summary>
    [ContextMenu("Test: Draw V")]
    public void TraceRune()
    {
        if (IsTraced)
        {
            Debug.Log("[Chalkboard] Levitate is already learned - ignored.");
            return;
        }
        if (!IsRuneShown)
        {
            Debug.Log($"[Chalkboard] Drew {_gesture} before the rune appeared - ignored.");
            return;
        }
        IsTraced = true;
        _pulsing = false;
        if (_rune != null) _rune.transform.localScale = _runeScale;
        StartCoroutine(Fade(1f, _learnedAlpha, 1f));
        Debug.Log("[Chalkboard] Rune traced.");
        OnRuneTraced?.Invoke();
    }

    [ContextMenu("Test: Show rune now")]
    private void TestShowRune()
    {
        if (!Application.isPlaying) return;
        _candleRoot = null; // skip waiting for Lumos
        ShowRune();
    }

    private IEnumerator RuneIn()
    {
        yield return WaitForCandles();
        if (_rune != null) _rune.SetActive(true);
        IsRuneShown = true;
        Debug.Log("[Chalkboard] The Levitate rune glows onto the board.");
        OnRuneShown?.Invoke();
        yield return Fade(0f, 1f, _fadeSeconds);
        _routine = null;
        if (!IsTraced) { _pulsing = true; _pulseStart = Time.time; }
    }

    // Waits until every candle under the candle root has its flame lit (the Lumos wave is done).
    private IEnumerator WaitForCandles()
    {
        if (_candleRoot == null) yield break;
        float giveUp = Time.time + _maxWaitSeconds;
        while (Time.time < giveUp && !AllCandlesLit()) yield return null;
        yield return new WaitForSeconds(_settleSeconds);
    }

    private bool AllCandlesLit()
    {
        foreach (Transform candle in _candleRoot)
        {
            var flame = candle.Find("Flame");
            if (flame != null && !flame.gameObject.activeInHierarchy) return false;
        }
        return true;
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
        {
            SetAlpha(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }
        SetAlpha(to);
    }

    private void Update()
    {
        if (!_pulsing || _pulse <= 0f) return;
        float k = 0.5f - 0.5f * Mathf.Cos((Time.time - _pulseStart) * _pulseSpeed * 2f * Mathf.PI);
        if (_runeLight != null) _runeLight.intensity = _runeLightIntensity * (1f + k * _pulse * 1.5f);
        if (_rune != null) _rune.transform.localScale = _runeScale * (1f + k * _pulse * 0.1f);
    }

    private void SetAlpha(float a)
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
