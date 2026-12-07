using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Text that is written in unreadable magical script until the Translate spell is cast on it.
///
/// On Start the text is replaced with nonsense of the same shape (same words, line breaks and
/// punctuation). Translate() (call it from the Translate spell; right-click "Test: Translate"
/// to try it) scrambles the letters and settles them one by one into the real text, then
/// raises OnTranslated. It only works once the spell in Required Spell has been learned;
/// before that it is ignored with a log message.
/// </summary>
public class Translatable : MonoBehaviour
{
    [Tooltip("The text that is unreadable until translated.")]
    [SerializeField] private TMP_Text _text;
    [Tooltip("What the text says once translated.")]
    [SerializeField, TextArea(3, 10)] private string _translatedText =
        "Not every lock is broken by force.\n\nThe oldest doors still answer to an old word.\n\nSpeak <b>Alohomora</b> before the sealed door.";
    [Tooltip("The SpellSource that teaches Translate. Translate() is ignored until it has been learned.")]
    [SerializeField] private SpellSource _requiredSpell;

    [Header("Effect")]
    [Tooltip("Seconds for the letters to scramble and settle into readable text.")]
    [SerializeField] private float _seconds = 3f;
    [Tooltip("Letters the unreadable script is made of.")]
    [SerializeField] private string _scriptLetters = "aehjklmnoqruvwxyzAEGHKMNQRVWXZ";
    [SerializeField] private Color _scriptColor = new Color(0.35f, 0.2f, 0.45f);
    [SerializeField] private Color _translatedColor = new Color(0.15f, 0.1f, 0.08f);
    [SerializeField] private AudioClip _translateClip;
    [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;

    public UnityEvent OnTranslated;

    public bool IsTranslated { get; private set; }
    public bool IsTranslating => _routine != null;

    private Coroutine _routine;
    private string _plain;    // translated text without rich-text tags
    private string _nonsense; // same shape as _plain

    private void Start()
    {
        _plain = StripTags(_translatedText);
        _nonsense = Scramble(_plain, new System.Random(1234), 1f);
        if (_text != null)
        {
            _text.text = _nonsense;
            _text.fontStyle |= FontStyles.Italic;
            _text.color = _scriptColor;
        }
    }

    [ContextMenu("Test: Translate")]
    public void Translate()
    {
        if (IsTranslated || IsTranslating)
        {
            Debug.Log("[Translate] Already translated - ignored.");
            return;
        }
        if (_requiredSpell != null && !_requiredSpell.IsLearned)
        {
            Debug.Log($"[Translate] Cast on {name} before {_requiredSpell.SpellName} was learned - ignored.");
            return;
        }
        if (!Application.isPlaying) return;
        Debug.Log($"[Translate] Translating {name}.");
        if (_translateClip != null) AudioSource.PlayClipAtPoint(_translateClip, transform.position, _volume);
        _routine = StartCoroutine(TranslateRoutine());
    }

    private IEnumerator TranslateRoutine()
    {
        var rng = new System.Random();
        // Each letter settles at its own moment, roughly left to right with some jitter.
        var settleAt = new float[_plain.Length];
        for (int i = 0; i < settleAt.Length; i++)
            settleAt[i] = Mathf.Clamp01(0.15f + 0.7f * i / Mathf.Max(1, _plain.Length) + (float)rng.NextDouble() * 0.15f);

        float nextShuffle = 0f;
        var sb = new StringBuilder(_plain.Length);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.1f, _seconds))
        {
            if (t >= nextShuffle)
            {
                nextShuffle = t + 0.03f;
                sb.Clear();
                for (int i = 0; i < _plain.Length; i++)
                    sb.Append(t >= settleAt[i] || !char.IsLetter(_plain[i])
                        ? _plain[i]
                        : _scriptLetters[rng.Next(_scriptLetters.Length)]);
                if (_text != null)
                {
                    _text.text = sb.ToString();
                    _text.color = Color.Lerp(_scriptColor, _translatedColor, t);
                }
            }
            yield return null;
        }

        if (_text != null)
        {
            _text.text = _translatedText;
            _text.fontStyle &= ~FontStyles.Italic;
            _text.color = _translatedColor;
        }
        IsTranslated = true;
        _routine = null;
        Debug.Log("[Translate] The page now reads: " + _plain.Replace("\n", " "));
        OnTranslated?.Invoke();
    }

    // Swaps every letter for a script letter, keeping spaces, line breaks and punctuation.
    private string Scramble(string s, System.Random rng, float amount)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
            sb.Append(char.IsLetter(c) && rng.NextDouble() < amount ? _scriptLetters[rng.Next(_scriptLetters.Length)] : c);
        return sb.ToString();
    }

    private static string StripTags(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", "");
}
