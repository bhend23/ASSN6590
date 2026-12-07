using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A door that swings open on its hinge when Open() is called (e.g. from BurningVines.OnBurned).
/// Put this on the door itself; its pivot must sit on the hinge edge (same as PotionDoor and
/// EscapeDoor). Right-click the component and pick "Open" to test it while playing.
/// </summary>
public class HingedDoor : MonoBehaviour
{
    [Tooltip("Degrees around the hinge. Flip the sign to swing the other way.")]
    [SerializeField] private float _openAngle = -90f;
    [SerializeField] private float _openSeconds = 3f;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _openClip;

    public UnityEvent OnOpened;

    public bool IsOpen { get; private set; }
    private bool _opening;

    [ContextMenu("Open")]
    public void Open()
    {
        if (IsOpen || _opening || !Application.isPlaying) return;
        StartCoroutine(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        _opening = true;
        if (_audio != null && _openClip != null) _audio.PlayOneShot(_openClip);
        Quaternion closed = transform.localRotation;
        Quaternion open = closed * Quaternion.Euler(0f, _openAngle, 0f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _openSeconds))
        {
            transform.localRotation = Quaternion.Slerp(closed, open, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        transform.localRotation = open;
        IsOpen = true;
        _opening = false;
        Debug.Log($"[Door] {name} opened.");
        OnOpened?.Invoke();
    }
}
