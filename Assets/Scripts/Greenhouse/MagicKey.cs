using System.Collections;
using Oculus.Interaction;
using UnityEngine;

/// <summary>
/// The key that appears inside the Starbloom when it blooms. It starts hidden; Reveal() (wired to
/// GrowingPlant.OnBloomed) grows it into view, and it hovers and turns slowly in the flower until
/// it is grabbed. Once let go it falls like a normal object, so it can be picked up again.
/// Fit it into the door with KeyLock.
///
/// Testing: right-click this component while playing and pick "Test: Reveal".
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class MagicKey : MonoBehaviour
{
    [SerializeField] private Grabbable _grabbable;
    [Tooltip("Seconds the key takes to grow into view.")]
    [SerializeField] private float _revealSeconds = 1f;
    [Tooltip("How far it drifts up and down while hovering, in metres.")]
    [SerializeField] private float _bobHeight = 0.012f;
    [SerializeField] private float _bobSpeed = 0.4f;
    [Tooltip("Degrees per second it turns while hovering.")]
    [SerializeField] private float _spin = 35f;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _revealClip;
    [Tooltip("If it ever falls this far below where it first hovered (e.g. through the floor), it floats back there.")]
    [SerializeField] private float _respawnDrop = 3f;

    public bool IsRevealed { get; private set; }
    public bool HasBeenGrabbed { get; private set; }

    private Rigidbody _rb;
    private Vector3 _hoverPosition;
    private Vector3 _fullScale;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _hoverPosition = transform.position;
        _fullScale = transform.localScale;
        _rb.isKinematic = true;
        // Small and light, so make sure fast drops can't tunnel through the floor.
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    private void OnEnable()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised += HandlePointerEvent;
    }

    private void OnDisable()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised -= HandlePointerEvent;
    }

    /// <summary>Wire GrowingPlant.OnBloomed to this.</summary>
    [ContextMenu("Test: Reveal")]
    public void Reveal()
    {
        if (IsRevealed || !Application.isPlaying) return;
        IsRevealed = true;
        gameObject.SetActive(true);
        StartCoroutine(RevealRoutine());
    }

    private IEnumerator RevealRoutine()
    {
        if (_audio != null && _revealClip != null) _audio.PlayOneShot(_revealClip);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _revealSeconds))
        {
            if (HasBeenGrabbed) break;
            float e = 1f - Mathf.Pow(1f - t, 3f);
            transform.localScale = _fullScale * e;
            yield return null;
        }
        transform.localScale = _fullScale;
    }

    private void Update()
    {
        if (HasBeenGrabbed)
        {
            if (transform.position.y < _hoverPosition.y - _respawnDrop) Respawn();
            return;
        }
        transform.position = _hoverPosition + Vector3.up * (Mathf.Sin(Time.time * _bobSpeed * Mathf.PI * 2f) * _bobHeight);
        transform.Rotate(0f, _spin * Time.deltaTime, 0f, Space.World);
    }

    // Fell out of the world: put it back where it first hovered, ready to grab again.
    private void Respawn()
    {
        if (_grabbable != null && _grabbable.SelectingPointsCount > 0) return;
        Debug.Log($"[{name}] Fell out of reach - floating back.");
        _rb.isKinematic = true;
        _rb.useGravity = false;
        transform.SetPositionAndRotation(_hoverPosition, Quaternion.identity);
        HasBeenGrabbed = false;
    }

    private void HandlePointerEvent(PointerEvent evt)
    {
        if (evt.Type == PointerEventType.Select)
        {
            HasBeenGrabbed = true;
            transform.localScale = _fullScale;
        }
        else if (evt.Type == PointerEventType.Unselect && isActiveAndEnabled)
        {
            StartCoroutine(AfterRelease());
        }
    }

    // Wait a frame so the Grabbable has finished its own release (it restores the old
    // isKinematic), then let the key fall if nobody is holding it.
    private IEnumerator AfterRelease()
    {
        yield return null;
        if (_grabbable != null && _grabbable.SelectingPointsCount > 0) yield break;
        _rb.isKinematic = false;
        _rb.useGravity = true;
    }
}
