using System.Collections;
using UnityEngine;

/// <summary>
/// One letter stone in the WordLock. Put it on a child of the WordLock object.
/// The stone needs a Collider (a Cube already has one) so the lock can tell when a hand touches it.
/// </summary>
public class LetterTile : MonoBehaviour
{
    [SerializeField] private string _letter = "A";
    [Tooltip("How much the stone shrinks for a moment when pressed.")]
    [SerializeField] private float _pressScale = 0.85f;

    public char Letter => string.IsNullOrEmpty(_letter) ? ' ' : char.ToUpperInvariant(_letter[0]);

    internal bool WasTouching;

    private Collider _collider;
    private Vector3 _startScale;
    private Coroutine _press;

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        _startScale = transform.localScale;
    }

    /// <summary>Closest point on this stone to a hand, used for touch detection.</summary>
    public Vector3 ClosestPoint(Vector3 point)
    {
        return _collider != null ? _collider.ClosestPoint(point) : transform.position;
    }

    public void PlayPress()
    {
        if (_press != null) StopCoroutine(_press);
        _press = StartCoroutine(PressRoutine());
    }

    private IEnumerator PressRoutine()
    {
        transform.localScale = _startScale * _pressScale;
        yield return new WaitForSeconds(0.15f);
        transform.localScale = _startScale;
        _press = null;
    }
}
