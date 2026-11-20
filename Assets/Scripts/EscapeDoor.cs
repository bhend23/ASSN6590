using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The cave's exit door. Listens to the word, chess and potion puzzles and, once ALL of them
/// are solved, plays the divine sound and slowly swings the door open on its hinge.
/// Put this on the door itself; its pivot must sit on the hinge edge (the Cobra doors do).
/// </summary>
public class EscapeDoor : MonoBehaviour
{
    [Header("Puzzles that must all be solved")]
    [SerializeField] private WordLock _wordLock;
    [SerializeField] private ChessPuzzle _chessPuzzle;
    [SerializeField] private PotionCauldron _potionCauldron;

    [Header("Opening")]
    [Tooltip("Degrees around the hinge. Negative swings out of the cave, positive swings in.")]
    [SerializeField] private float _openAngle = -90f;
    [SerializeField] private float _openSeconds = 6f;
    [Tooltip("Pause after the last puzzle is solved, so its own solve sound can finish.")]
    [SerializeField] private float _delaySeconds = 1f;

    [Header("Feedback")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _divineClip;

    public UnityEvent OnOpened;

    public bool IsOpen { get; private set; }

    private bool _opening;

    private void OnEnable()
    {
        if (_wordLock != null) _wordLock.OnSolved.AddListener(CheckAllSolved);
        if (_chessPuzzle != null) _chessPuzzle.OnSolved.AddListener(CheckAllSolved);
        if (_potionCauldron != null) _potionCauldron.OnSolved.AddListener(CheckAllSolved);
    }

    private void OnDisable()
    {
        if (_wordLock != null) _wordLock.OnSolved.RemoveListener(CheckAllSolved);
        if (_chessPuzzle != null) _chessPuzzle.OnSolved.RemoveListener(CheckAllSolved);
        if (_potionCauldron != null) _potionCauldron.OnSolved.RemoveListener(CheckAllSolved);
    }

    private void CheckAllSolved()
    {
        if (_opening) return;
        if (!IsSolved(_wordLock) || !IsSolved(_chessPuzzle) || !IsSolved(_potionCauldron)) return;
        _opening = true;
        StartCoroutine(OpenRoutine());
    }

    private static bool IsSolved(Object puzzle)
    {
        if (puzzle == null) return false; // unassigned puzzles never count as solved
        if (puzzle is WordLock w) return w.IsSolved;
        if (puzzle is ChessPuzzle c) return c.IsSolved;
        if (puzzle is PotionCauldron p) return p.IsSolved;
        return false;
    }

    private IEnumerator OpenRoutine()
    {
        yield return new WaitForSeconds(_delaySeconds);

        if (_audioSource != null && _divineClip != null) _audioSource.PlayOneShot(_divineClip);

        Quaternion closed = transform.localRotation;
        Quaternion open = closed * Quaternion.Euler(0f, _openAngle, 0f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, _openSeconds);
            transform.localRotation = Quaternion.Slerp(closed, open, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        IsOpen = true;
        OnOpened?.Invoke();
    }
}
