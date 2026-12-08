using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Meta.WitAi.Json;
using Oculus.Voice;
using UnityEngine;
using UnityEngine.Events;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Listens for spoken spell words with the Meta Voice SDK (AppVoiceExperience, using the SDK's
/// Built-in English Wit app, so no Wit.ai account is needed).
///
/// The SpellCaster owns it: SetWords() gives it the words that count right now (the loaded spell's
/// spellings, plus "Alohomora" near the sealed door). The mic is open only while there is at least
/// one word to listen for; it re-opens itself after each utterance. As soon as a transcription
/// (partial or full) matches one of the words, OnSpellHeard is raised once for that utterance.
///
/// Matching ignores case, spaces, hyphens and punctuation, and forgives a letter or two
/// ("loomis" -> lumos, "aloha mora" -> alohomora), because the speech model only knows English
/// and writes Latin-ish words however it can. Every transcription is logged as
///   [Voice] Heard "..."
/// so spellings the headset actually produces can be added to the SpellCaster's word lists.
///
/// On Quest the microphone needs the RECORD_AUDIO runtime permission; it is requested on start.
/// </summary>
public class SpellVoiceListener : MonoBehaviour
{
    [SerializeField] private AppVoiceExperience _voice;
    [Tooltip("Pause before re-opening the mic after a request ends.")]
    [SerializeField] private float _reactivateDelay = 0.1f;
    [Tooltip("Forgive this many wrong letters in words of 5-7 letters (twice as many from 8 letters).")]
    [SerializeField, Range(0, 2)] private int _typoTolerance = 1;

    /// <summary>Raised once per matched utterance: the spell's name and what was heard.</summary>
    public event Action<string, string> SpellHeard;
    /// <summary>Same, for the Inspector.</summary>
    public UnityEvent<string> OnIncantation;

    public bool IsListening { get; private set; }
    public string LastTranscription { get; private set; } = "";

    private readonly Dictionary<string, string[]> _words = new Dictionary<string, string[]>();
    private bool _matchedThisRequest;
    private Coroutine _restart;

    private void Start()
    {
        RequestMicPermission();
    }

    /// <summary>Asks for microphone access on Quest (the editor and desktop don't need it).</summary>
    public static void RequestMicPermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            Debug.Log("[Voice] Asking for microphone permission.");
            Permission.RequestUserPermission(Permission.Microphone);
        }
#endif
    }

    private static bool HasMicPermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
        return true;
#endif
    }

    private void OnEnable()
    {
        if (_voice == null) return;
        _voice.VoiceEvents.OnPartialTranscription.AddListener(HandleTranscription);
        _voice.VoiceEvents.OnFullTranscription.AddListener(HandleFullTranscription);
        _voice.VoiceEvents.OnResponse.AddListener(HandleResponse);
        _voice.VoiceEvents.OnRequestCompleted.AddListener(HandleRequestEnded);
        _voice.VoiceEvents.OnError.AddListener(HandleError);
    }

    private void OnDisable()
    {
        if (_voice == null) return;
        _voice.VoiceEvents.OnPartialTranscription.RemoveListener(HandleTranscription);
        _voice.VoiceEvents.OnFullTranscription.RemoveListener(HandleFullTranscription);
        _voice.VoiceEvents.OnResponse.RemoveListener(HandleResponse);
        _voice.VoiceEvents.OnRequestCompleted.RemoveListener(HandleRequestEnded);
        _voice.VoiceEvents.OnError.RemoveListener(HandleError);
        StopListening();
    }

    /// <summary>
    /// Sets the words that count, per spell (spell name -> accepted spellings). An empty set closes
    /// the mic; a non-empty one opens it.
    /// </summary>
    public void SetWords(IReadOnlyDictionary<string, string[]> wordsBySpell)
    {
        _words.Clear();
        if (wordsBySpell != null)
            foreach (var kv in wordsBySpell) if (kv.Value != null && kv.Value.Length > 0) _words[kv.Key] = kv.Value;
        if (_words.Count > 0) StartListening();
        else StopListening();
    }

    private void StartListening()
    {
        if (_voice == null || IsListening) return;
        if (!HasMicPermission())
        {
            Debug.LogWarning("[Voice] No microphone permission - spells can't hear you. Asking again.");
            RequestMicPermission();
            return;
        }
        IsListening = true;
        Activate();
        Debug.Log("[Voice] Listening for: " + string.Join(", ", _words.Keys));
    }

    private void StopListening()
    {
        if (IsListening) Debug.Log("[Voice] Mic closed.");
        IsListening = false;
        if (_restart != null) { StopCoroutine(_restart); _restart = null; }
        if (_voice != null && _voice.Active) _voice.Deactivate();
    }

    private void Activate()
    {
        _matchedThisRequest = false;
        if (!_voice.Active && !_voice.IsRequestActive) _voice.Activate();
    }

    private void HandleFullTranscription(string text)
    {
        if (!string.IsNullOrWhiteSpace(text)) Debug.Log($"[Voice] Heard \"{text}\"");
        HandleTranscription(text);
    }

    private void HandleTranscription(string text)
    {
        LastTranscription = text;
        if (!IsListening || _matchedThisRequest || string.IsNullOrWhiteSpace(text)) return;
        string spell = Match(text);
        if (spell == null) return;
        _matchedThisRequest = true;
        Debug.Log($"[Voice] \"{text}\" -> {spell}");
        SpellHeard?.Invoke(spell, text);
        OnIncantation?.Invoke(text);
    }

    // Text requests (and some backends) only deliver the transcription inside the response.
    private void HandleResponse(WitResponseNode response)
    {
        if (response == null) return;
        string text = response["text"].Value;
        if (!string.IsNullOrEmpty(text)) HandleTranscription(text);
    }

    private void HandleRequestEnded()
    {
        if (IsListening && isActiveAndEnabled && _restart == null) _restart = StartCoroutine(Reactivate());
    }

    private void HandleError(string error, string message)
    {
        Debug.LogWarning($"[Voice] Error: {error} {message}");
        HandleRequestEnded();
    }

    private IEnumerator Reactivate()
    {
        yield return new WaitForSeconds(_reactivateDelay);
        // Wait for the previous request to fully wind down before opening the mic again.
        while (_voice.IsRequestActive) yield return null;
        _restart = null;
        if (IsListening) Activate();
    }

    /// <summary>Which spell (if any) a transcription says.</summary>
    public string Match(string text)
    {
        string heard = Squash(text);
        if (heard.Length == 0) return null;
        string bestSpell = null;
        int bestErrors = int.MaxValue;
        foreach (var kv in _words)
            foreach (var w in kv.Value)
            {
                string word = Squash(w);
                if (word.Length == 0) continue;
                int allowed = word.Length >= 8 ? _typoTolerance * 2 : word.Length >= 5 ? _typoTolerance : 0;
                int errors = BestSubstringDistance(heard, word, allowed);
                if (errors <= allowed && errors < bestErrors) { bestErrors = errors; bestSpell = kv.Key; }
            }
        return bestSpell;
    }

    /// <summary>Lower case letters only: "Aloha-Mora!" -> "alohamora".</summary>
    public static string Squash(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s) if (char.IsLetter(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    // Smallest edit distance between the word and any stretch of the transcription (so the word may
    // sit inside a longer sentence). Gives up early above maxErrors.
    private static int BestSubstringDistance(string text, string word, int maxErrors)
    {
        if (text.Contains(word)) return 0;
        if (maxErrors <= 0) return int.MaxValue;
        // Approximate substring matching (Sellers): free start and end positions in the text.
        int m = word.Length;
        var prev = new int[m + 1];
        var cur = new int[m + 1];
        for (int i = 0; i <= m; i++) prev[i] = i;
        int best = prev[m];
        foreach (char tc in text)
        {
            cur[0] = 0;
            for (int i = 1; i <= m; i++)
            {
                int cost = word[i - 1] == tc ? 0 : 1;
                cur[i] = Mathf.Min(Mathf.Min(cur[i - 1] + 1, prev[i] + 1), prev[i - 1] + cost);
            }
            best = Mathf.Min(best, cur[m]);
            var tmp = prev; prev = cur; cur = tmp;
        }
        return best;
    }
}
