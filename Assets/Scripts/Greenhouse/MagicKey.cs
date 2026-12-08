using System.Collections;
using Oculus.Interaction;
using UnityEngine;

/// <summary>
/// The key that appears inside the Starbloom when it blooms. It starts hidden; Reveal() (wired to
/// GrowingPlant.OnBloomed) grows it into view, and it hovers and turns slowly in the flower until
/// it is grabbed. Once let go it falls like a normal object, so it can be picked up again.
/// Fit it into the door with KeyLock.
///
/// Also used for the seed that comes out of the melted ice (fit it into the pot with SeedSocket).
///
/// Grabbing: squeeze a controller's grip within Grab Radius of it and it is held in front of that
/// hand until the grip is let go (then it falls, keeping the throw). This is done here rather than
/// by the Interaction SDK, whose grab kept losing these small objects inside the hand.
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
    [Tooltip("When revealed lower than this above the floor (e.g. the seed from ice that melted on the ground), it floats up to this height so it is easy to reach. 0 = stay put.")]
    [SerializeField] private float _minHeightAboveFloor = 1.0f;

    [Header("Controller grab")]
    [Tooltip("Controller anchors (OVRCameraRig/TrackingSpace/LeftHandAnchor/LeftControllerAnchor and the right one).")]
    [SerializeField] private Transform _leftHand;
    [SerializeField] private Transform _rightHand;
    [Tooltip("How close (metres) the controller must be to the object's surface to grab it.")]
    [SerializeField] private float _grabRadius = 0.13f;
    [Tooltip("Where it sits while held, in the controller's local space: a little in front of the fist so the hand doesn't hide it.")]
    [SerializeField] private Vector3 _holdOffset = new Vector3(0f, -0.01f, 0.09f);
    [SerializeField] private float _gripPress = 0.55f;
    [SerializeField] private float _gripRelease = 0.35f;

    public bool IsRevealed { get; private set; }
    public bool HasBeenGrabbed { get; private set; }
    /// <summary>The controller anchor holding it, or null.</summary>
    public Transform HeldBy { get; private set; }
    public bool IsHeld => HeldBy != null;

    private Rigidbody _rb;
    private Vector3 _hoverPosition;
    private Vector3 _fullScale;
    private Vector3 _defaultHoldOffset;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _hoverPosition = transform.position;
        _fullScale = transform.localScale;
        _defaultHoldOffset = _holdOffset;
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
        // A socket switching this off takes it out of the hand.
        HeldBy = null;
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
        Vector3 from = transform.position;
        _hoverPosition = ReachableHoverPoint(from);
        // Rise over a little longer than the grow-in when it has far to go.
        float seconds = Mathf.Max(_revealSeconds, Vector3.Distance(from, _hoverPosition) * 1.2f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
        {
            if (HasBeenGrabbed) break;
            float e = 1f - Mathf.Pow(1f - t, 3f);
            transform.localScale = _fullScale * Mathf.Min(1f, e * seconds / Mathf.Max(0.01f, _revealSeconds));
            transform.position = Vector3.Lerp(from, _hoverPosition, e);
            yield return null;
        }
        transform.localScale = _fullScale;
    }

    // Raises a hover point that is too close to the floor (static scenery below it) up to Min Height Above Floor.
    private Vector3 ReachableHoverPoint(Vector3 p)
    {
        if (_minHeightAboveFloor <= 0f) return p;
        float best = float.MaxValue, floorY = 0f;
        foreach (var hit in Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.attachedRigidbody != null) continue; // ice, potions, itself: only the room counts
            if (hit.distance < best) { best = hit.distance; floorY = hit.point.y; }
        }
        if (best == float.MaxValue) return p;
        if (p.y >= floorY + _minHeightAboveFloor) return p;
        Debug.Log($"[{name}] Revealed near the floor - floating up to reach.");
        return new Vector3(p.x, floorY + _minHeightAboveFloor, p.z);
    }

    private void Update()
    {
        UpdateControllerGrab();
        if (IsHeld) return;
        if (HasBeenGrabbed)
        {
            if (transform.position.y < _hoverPosition.y - _respawnDrop) Respawn();
            return;
        }
        transform.position = _hoverPosition + Vector3.up * (Mathf.Sin(Time.time * _bobSpeed * Mathf.PI * 2f) * _bobHeight);
        transform.Rotate(0f, _spin * Time.deltaTime, 0f, Space.World);
    }

    // ---- Controller grab ----

    // Test overrides: when set, these replace the real grip values (0..1) so the grab can be tested without a headset.
    [System.NonSerialized] public float? TestGripLeft, TestGripRight;

    private bool _leftDown, _rightDown;
    private Quaternion _holdRotation;
    private Vector3 _holdLocal;
    private float _holdBlend;
    private Vector3 _lastPos, _velocity;

    private float Grip(bool left)
    {
        float? test = left ? TestGripLeft : TestGripRight;
        if (test.HasValue) return test.Value;
        return OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch);
    }

    private void UpdateControllerGrab()
    {
        HandleHand(true, _leftHand, ref _leftDown);
        HandleHand(false, _rightHand, ref _rightDown);

        if (!IsHeld) return;
        // Ease from where it was grabbed into the hold point in front of the hand.
        _holdBlend = Mathf.MoveTowards(_holdBlend, 1f, Time.deltaTime / 0.15f);
        Vector3 local = Vector3.Lerp(_holdLocal, _holdOffset, Mathf.SmoothStep(0f, 1f, _holdBlend));
        Vector3 pos = HeldBy.TransformPoint(local);
        Quaternion rot = HeldBy.rotation * _holdRotation;
        if (Time.deltaTime > 0f) _velocity = Vector3.Lerp(_velocity, (pos - _lastPos) / Time.deltaTime, 0.5f);
        _lastPos = pos;
        transform.SetPositionAndRotation(pos, rot);
        _rb.position = pos;
        _rb.rotation = rot;
    }

    private void HandleHand(bool left, Transform hand, ref bool down)
    {
        if (hand == null) return;
        float g = Grip(left);
        bool wasDown = down;
        down = wasDown ? g > _gripRelease : g > _gripPress;

        if (down && !wasDown && !IsHeld && IsRevealed && InReach(hand)) Grab(hand, left);
        else if (!down && wasDown && HeldBy == hand) Release();
    }

    /// <summary>True if the controller is within Grab Radius of this object's colliders.</summary>
    public bool InReach(Transform hand)
    {
        Vector3 p = hand.position;
        bool any = false;
        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c.isTrigger) continue;
            any = true;
            if ((c.ClosestPoint(p) - p).sqrMagnitude <= _grabRadius * _grabRadius) return true;
        }
        return !any && (transform.position - p).sqrMagnitude <= _grabRadius * _grabRadius;
    }

    private void Grab(Transform hand, bool left)
    {
        HeldBy = hand;
        HasBeenGrabbed = true;
        transform.localScale = _fullScale;
        _rb.isKinematic = true;
        _rb.useGravity = false;
        _holdLocal = hand.InverseTransformPoint(transform.position);
        _holdRotation = Quaternion.Inverse(hand.rotation) * transform.rotation;
        _holdBlend = _holdLocal.magnitude < _holdOffset.magnitude ? 0f : 1f;
        if (_holdBlend >= 1f) _holdOffset = _holdLocal; // grabbed from a bit away: keep it where it is
        _lastPos = transform.position;
        _velocity = Vector3.zero;
        if (!TestGripLeft.HasValue && !TestGripRight.HasValue) StartCoroutine(Buzz(left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch));
        Debug.Log($"[{name}] Grabbed ({(left ? "left" : "right")} hand).");
    }

    private void Release()
    {
        HeldBy = null;
        _holdOffset = _defaultHoldOffset;
        _rb.isKinematic = false;
        _rb.useGravity = true;
        _rb.linearVelocity = Vector3.ClampMagnitude(_velocity, 6f);
        Debug.Log($"[{name}] Let go.");
    }

    private static IEnumerator Buzz(OVRInput.Controller c)
    {
        OVRInput.SetControllerVibration(0.4f, 0.5f, c);
        yield return new WaitForSeconds(0.08f);
        OVRInput.SetControllerVibration(0f, 0f, c);
    }

    // ---- Testing without a headset: drives the Grabbable like a hand would. ----
    private const int TestPointer = 990001;

    /// <summary>Testing only: grabs it and moves the grab point by offset (world space).</summary>
    public void TestGrab(Vector3 offset)
    {
        if (_grabbable == null) return;
        var pose = new Pose(transform.position, transform.rotation);
        _grabbable.ProcessPointerEvent(new PointerEvent(TestPointer, PointerEventType.Hover, pose));
        _grabbable.ProcessPointerEvent(new PointerEvent(TestPointer, PointerEventType.Select, pose));
        _grabbable.ProcessPointerEvent(new PointerEvent(TestPointer, PointerEventType.Move, new Pose(pose.position + offset, pose.rotation)));
    }

    /// <summary>Testing only: moves a TestGrab to a world position.</summary>
    public void TestMoveTo(Vector3 position)
    {
        if (_grabbable == null) return;
        _grabbable.ProcessPointerEvent(new PointerEvent(TestPointer, PointerEventType.Move, new Pose(position, transform.rotation)));
    }

    /// <summary>Testing only: lets go of a TestGrab.</summary>
    public void TestRelease()
    {
        if (_grabbable == null) return;
        var pose = new Pose(transform.position, transform.rotation);
        _grabbable.ProcessPointerEvent(new PointerEvent(TestPointer, PointerEventType.Unselect, pose));
        _grabbable.ProcessPointerEvent(new PointerEvent(TestPointer, PointerEventType.Unhover, pose));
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
