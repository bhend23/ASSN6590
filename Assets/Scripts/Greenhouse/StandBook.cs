using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A book that lies on a stand and opens in place, such as the gardening book in the greenhouse.
///
/// It starts closed. Open() (wire it to the dragonfly swarm's Freezable.OnFrozen) hides the closed
/// model and swings the two halves of the open spread down flat, so the pages can be read.
///
/// The text on the pages is ordinary TextMeshPro under the spread; edit it in the Inspector.
/// Outside Play mode, right-click > "Test: Open" shows the open pages straight away so they can be
/// edited, and "Test: Close" puts the book back. Play mode always starts closed.
///
/// Text listed in Hidden Until Revealed starts blank and fades in when RevealHidden() is called
/// (wire it to GrowingPlant.OnSprouted). Outside Play mode, "Test: Reveal hidden writing" shows it
/// for editing; Play mode always starts with it hidden.
/// </summary>
public class StandBook : MonoBehaviour
{
    [Tooltip("The closed book model, hidden while the book is open.")]
    [SerializeField] private GameObject _closedVisual;
    [Tooltip("The open two-page spread (pages, covers and text). Hidden while closed.")]
    [SerializeField] private GameObject _openSpread;
    [Tooltip("Hinge of the left half (rotates around its local Y).")]
    [SerializeField] private Transform _leftHinge;
    [Tooltip("Hinge of the right half (rotates around its local Y).")]
    [SerializeField] private Transform _rightHinge;
    [Tooltip("How far each half is folded up when the book is shut, in degrees.")]
    [SerializeField] private float _closedAngle = 88f;
    [SerializeField] private float _openSeconds = 0.8f;
    [Tooltip("Optional sound played as the book opens.")]
    [SerializeField] private AudioClip _openClip;
    [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;

    [Header("Hidden writing")]
    [Tooltip("Text on the pages that stays blank until RevealHidden() is called (e.g. the Grow spell, revealed when the plant sprouts).")]
    [SerializeField] private TMP_Text[] _hiddenUntilRevealed;
    [SerializeField] private float _revealSeconds = 2f;
    [Tooltip("Optional sound played as the hidden writing appears.")]
    [SerializeField] private AudioClip _revealClip;

    public UnityEvent OnOpened;
    public UnityEvent OnRevealed;

    public bool IsOpen { get; private set; }
    public bool IsRevealed { get; private set; }

    private Coroutine _routine;

    private void Start()
    {
        IsOpen = false;
        ShowClosed();
        IsRevealed = false;
        SetHiddenAlpha(0f);
    }

    /// <summary>Wire to GrowingPlant.OnSprouted. The hidden writing fades in (whether or not the book is open yet).</summary>
    [ContextMenu("Test: Reveal hidden writing")]
    public void RevealHidden()
    {
        if (!Application.isPlaying) { SetHiddenAlpha(1f); return; }
        if (IsRevealed) return;
        IsRevealed = true;
        if (_revealClip != null) AudioSource.PlayClipAtPoint(_revealClip, transform.position, _volume);
        StartCoroutine(RevealRoutine());
        Debug.Log($"[StandBook] {name}: hidden writing revealed.");
        OnRevealed?.Invoke();
    }

    private IEnumerator RevealRoutine()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _revealSeconds))
        {
            SetHiddenAlpha(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        SetHiddenAlpha(1f);
    }

    private void SetHiddenAlpha(float alpha)
    {
        if (_hiddenUntilRevealed == null) return;
        foreach (var t in _hiddenUntilRevealed)
        {
            if (t == null) continue;
            t.alpha = alpha;
            t.enabled = alpha > 0f;
        }
    }

    [ContextMenu("Test: Open")]
    public void Open()
    {
        if (!Application.isPlaying)
        {
            ShowOpen();
            return;
        }
        if (IsOpen) return;
        IsOpen = true;
        if (_closedVisual != null) _closedVisual.SetActive(false);
        if (_openSpread != null) _openSpread.SetActive(true);
        SetOpenAmount(0f);
        if (_openClip != null) AudioSource.PlayClipAtPoint(_openClip, transform.position, _volume);
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(OpenRoutine());
        Debug.Log($"[StandBook] {name} opened.");
        OnOpened?.Invoke();
    }

    [ContextMenu("Test: Close")]
    public void Close()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        IsOpen = false;
        ShowClosed();
    }

    private IEnumerator OpenRoutine()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _openSeconds))
        {
            SetOpenAmount(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        SetOpenAmount(1f);
        _routine = null;
    }

    private void ShowOpen()
    {
        if (_closedVisual != null) _closedVisual.SetActive(false);
        if (_openSpread != null) _openSpread.SetActive(true);
        SetOpenAmount(1f);
    }

    private void ShowClosed()
    {
        SetOpenAmount(0f);
        if (_openSpread != null) _openSpread.SetActive(false);
        if (_closedVisual != null) _closedVisual.SetActive(true);
    }

    private void SetOpenAmount(float amount)
    {
        float angle = _closedAngle * (1f - amount);
        // Both halves fold up towards the reader while shut and lie flat when open.
        if (_leftHinge != null) _leftHinge.localRotation = Quaternion.Euler(0f, -angle, 0f);
        if (_rightHinge != null) _rightHinge.localRotation = Quaternion.Euler(0f, angle, 0f);
    }
}
