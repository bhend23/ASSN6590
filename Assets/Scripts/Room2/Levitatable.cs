using System.Collections;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Put this on anything the Levitate spell can pull down from a high shelf
/// (the glowing recipe book, potion ingredients, Room 3's ice block).
///
/// The object needs a Collider and a Rigidbody. If it's grabbable (Interaction SDK grab
/// quick action), it floats to the player and hovers until they grab it.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Levitatable : MonoBehaviour
{
    [Tooltip("Seconds it takes to float from the shelf to the player.")]
    [SerializeField] private float _floatSeconds = 2f;
    [Tooltip("Seconds it hovers in front of the player before dropping, if nobody grabs it.")]
    [SerializeField] private float _hoverSeconds = 8f;
    [Tooltip("Optional: shown while the wand is aiming at this object (e.g. a glow or outline child).")]
    [SerializeField] private GameObject _highlight;
    [Tooltip("Optional sound while floating.")]
    [SerializeField] private AudioSource _floatAudio;

    public UnityEvent OnLevitated;

    public bool IsFloating { get; private set; }

    private Rigidbody _rb;
    private Grabbable _grabbable;
    private bool _savedGravity;
    private bool _grabbed;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _grabbable = GetComponentInChildren<Grabbable>();
        SetHighlighted(false);
    }

    private void OnEnable()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised += HandlePointerEvent;
    }

    private void OnDisable()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised -= HandlePointerEvent;
        if (IsFloating) Release();
    }

    public void SetHighlighted(bool on)
    {
        if (_highlight != null) _highlight.SetActive(on);
    }

    /// <summary>Floats the object to a spot in front of the player's head.</summary>
    public void FloatTo(Transform head)
    {
        if (IsFloating || head == null) return;
        StartCoroutine(FloatRoutine(head));
    }

    private IEnumerator FloatRoutine(Transform head)
    {
        IsFloating = true;
        _grabbed = false;
        SetHighlighted(false);
        _savedGravity = _rb.useGravity;
        _rb.useGravity = false;
        if (_floatAudio != null) _floatAudio.Play();
        OnLevitated?.Invoke();

        Vector3 start = _rb.position;
        for (float t = 0f; t < 1f && !_grabbed; t += Time.deltaTime / Mathf.Max(0.01f, _floatSeconds))
        {
            Vector3 target = HoverPoint(head);
            // Arc up a little first so it doesn't scrape through the shelf.
            Vector3 p = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.4f;
            MoveTowards(p);
            yield return new WaitForFixedUpdate();
        }

        for (float t = 0f; t < _hoverSeconds && !_grabbed; t += Time.fixedDeltaTime)
        {
            MoveTowards(HoverPoint(head) + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.03f);
            yield return new WaitForFixedUpdate();
        }

        Release();
    }

    private static Vector3 HoverPoint(Transform head)
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        return head.position + forward * 0.5f - Vector3.up * 0.3f;
    }

    // Drive the body with velocity, so it still bumps into things instead of passing through walls.
    private void MoveTowards(Vector3 target)
    {
        if (_rb.isKinematic) { _rb.MovePosition(target); return; }
        _rb.linearVelocity = (target - _rb.position) / Mathf.Max(Time.fixedDeltaTime, 0.001f) * 0.2f;
        _rb.angularVelocity *= 0.9f;
    }

    private void Release()
    {
        IsFloating = false;
        _rb.useGravity = _savedGravity;
        if (_floatAudio != null) _floatAudio.Stop();
    }

    private void HandlePointerEvent(PointerEvent evt)
    {
        // The player grabbed it: stop floating and let the grab take over.
        if (evt.Type == PointerEventType.Select && IsFloating)
        {
            _grabbed = true;
            StopAllCoroutines();
            Release();
        }
    }
}
