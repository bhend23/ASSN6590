using System.Collections;
using Meta.WitAi;
using Meta.WitAi.Json;
using Oculus.Voice;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Listens for a spoken incantation with the Meta Voice SDK (AppVoiceExperience, using the
/// SDK's Built-in English Wit app, so no Wit.ai account is needed).
/// While listening it keeps re-activating the mic after each utterance, and raises
/// OnIncantation as soon as any transcription (partial or full) contains the keyword.
/// </summary>
public class SpellVoiceListener : MonoBehaviour
{
    [SerializeField] private AppVoiceExperience _voice;
    [Tooltip("Spoken words that trigger the spell (lower case). Compared with spaces removed, so " +
             "\"fire ball\" also matches \"fireball\".")]
    [SerializeField] private string[] _keywords = { "fireball" };
    [Tooltip("Pause before re-opening the mic after a request ends.")]
    [SerializeField] private float _reactivateDelay = 0.1f;

    /// <summary>Raised once per matched utterance with the matched transcription.</summary>
    public UnityEvent<string> OnIncantation;

    public bool IsListening { get; private set; }
    public string LastTranscription { get; private set; } = "";

    private bool _matchedThisRequest;
    private Coroutine _restart;

    private void OnEnable()
    {
        if (_voice == null) return;
        _voice.VoiceEvents.OnPartialTranscription.AddListener(HandleTranscription);
        _voice.VoiceEvents.OnFullTranscription.AddListener(HandleTranscription);
        _voice.VoiceEvents.OnResponse.AddListener(HandleResponse);
        _voice.VoiceEvents.OnRequestCompleted.AddListener(HandleRequestEnded);
        _voice.VoiceEvents.OnError.AddListener(HandleError);
    }

    private void OnDisable()
    {
        if (_voice == null) return;
        _voice.VoiceEvents.OnPartialTranscription.RemoveListener(HandleTranscription);
        _voice.VoiceEvents.OnFullTranscription.RemoveListener(HandleTranscription);
        _voice.VoiceEvents.OnResponse.RemoveListener(HandleResponse);
        _voice.VoiceEvents.OnRequestCompleted.RemoveListener(HandleRequestEnded);
        _voice.VoiceEvents.OnError.RemoveListener(HandleError);
        StopListening();
    }

    public void StartListening()
    {
        if (_voice == null || IsListening) return;
        IsListening = true;
        Activate();
        Debug.Log("[Wand] Listening for the incantation...");
    }

    public void StopListening()
    {
        IsListening = false;
        if (_restart != null) { StopCoroutine(_restart); _restart = null; }
        if (_voice != null && _voice.Active) _voice.Deactivate();
    }

    private void Activate()
    {
        _matchedThisRequest = false;
        if (!_voice.Active && !_voice.IsRequestActive) _voice.Activate();
    }

    private void HandleTranscription(string text)
    {
        LastTranscription = text;
        if (!IsListening || _matchedThisRequest || !Matches(text)) return;
        _matchedThisRequest = true;
        Debug.Log($"[Wand] Heard \"{text}\".");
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
        Debug.LogWarning($"[Wand] Voice error: {error} {message}");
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

    private bool Matches(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string squashed = text.ToLowerInvariant().Replace(" ", "").Replace("-", "");
        foreach (var k in _keywords)
            if (!string.IsNullOrEmpty(k) && squashed.Contains(k.ToLowerInvariant().Replace(" ", ""))) return true;
        return false;
    }
}
