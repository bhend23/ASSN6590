using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Somewhere a spell can be learned (the chalkboard rune, a page in a book...).
///
/// Call Learn() (usually from another component's event in the Inspector). The first time,
/// it logs the spell, plays a chime, floats a "New spell learned: ___" message in front of the
/// player and raises OnSpellLearned with the spell's name. Learning the same spell again is
/// ignored. OnSpellLearned is ready to be wired to SpellBook.Learn(name) later.
/// </summary>
public class SpellSource : MonoBehaviour
{
    [Tooltip("Name of the spell this source teaches, e.g. Levitate.")]
    [SerializeField] private string _spellName = "Levitate";

    [Header("Feedback")]
    [Tooltip("Player head (OVRCameraRig/TrackingSpace/CenterEyeAnchor). Uses the main camera if empty.")]
    [SerializeField] private Transform _head;
    [SerializeField] private AudioClip _learnedClip;
    [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
    [Tooltip("How far in front of the player the message appears, in metres.")]
    [SerializeField] private float _messageDistance = 1.2f;
    [SerializeField] private float _messageSeconds = 3.5f;
    [SerializeField] private Color _messageColor = new Color(1f, 0.92f, 0.6f);

    /// <summary>Raised once, with the spell's name, when the spell is learned.</summary>
    public UnityEvent<string> OnSpellLearned;

    public string SpellName => _spellName;
    public bool IsLearned { get; private set; }

    [ContextMenu("Test: Learn spell")]
    public void Learn()
    {
        if (IsLearned)
        {
            Debug.Log($"[Spells] {_spellName} is already learned - ignored.");
            return;
        }
        IsLearned = true;
        Debug.Log($"[Spells] New spell learned: {SpellNames.Display(_spellName)} ({_spellName})");

        Transform head = Head();
        if (_learnedClip != null)
            AudioSource.PlayClipAtPoint(_learnedClip, head != null ? head.position : transform.position, _volume);
        if (head != null && Application.isPlaying) StartCoroutine(ShowMessage(head));

        OnSpellLearned?.Invoke(_spellName);
    }

    private Transform Head()
    {
        if (_head != null) return _head;
        return Camera.main != null ? Camera.main.transform : null;
    }

    // A short-lived world-space message that hovers in front of the player, drifts up and fades.
    private IEnumerator ShowMessage(Transform head)
    {
        var go = new GameObject($"SpellLearned_{_spellName}");
        var text = go.AddComponent<TextMeshPro>();
        text.text = $"New spell learned:\n<size=150%><b>{SpellNames.Display(_spellName)}</b></size>";
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 0.6f;
        text.color = _messageColor;
        text.rectTransform.sizeDelta = new Vector2(1.2f, 0.4f);

        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        Vector3 start = head.position + forward * _messageDistance - Vector3.up * 0.1f;

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.1f, _messageSeconds))
        {
            go.transform.position = start + Vector3.up * (0.12f * t);
            // Face the reader (TextMeshPro is readable from behind its forward axis).
            go.transform.rotation = Quaternion.LookRotation(go.transform.position - head.position);
            // Quick fade in, hold, slow fade out.
            text.alpha = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((1f - t) / 0.35f);
            yield return null;
        }
        Destroy(go);
    }
}
