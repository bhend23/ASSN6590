using System.Collections;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The glowing book on the classroom's tall shelf.
///
/// It waits on the shelf (kinematic, colliders off so Levitate can't target it) until
/// AllowLevitation() is called (wire it to the Levitate SpellSource's OnSpellLearned).
/// ReleaseFromShelf() (wire it to the book's Levitatable.OnLevitated) lets physics take over.
/// Grabbing it also takes it off the shelf.
///
/// While the player holds it, the closed book opens into a two-page spread that turns to face
/// the reader. Looking at the open book for a couple of seconds raises OnLeftPageRead
/// (wire it to the Translate SpellSource.Learn). Letting go closes it again.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class GlowingBook : MonoBehaviour
{
    [Header("Shelf")]
    [Tooltip("The book's colliders. Off until Levitate is learned.")]
    [SerializeField] private Collider[] _colliders;

    [Header("Visuals")]
    [Tooltip("The closed book model, hidden while the book is open.")]
    [SerializeField] private GameObject _closedVisual;
    [Tooltip("The open two-page spread (pages and covers). Hidden while closed.")]
    [SerializeField] private Transform _openSpread;
    [Tooltip("Hinge of the left half (rotates around its local Y).")]
    [SerializeField] private Transform _leftHinge;
    [Tooltip("Hinge of the right half (rotates around its local Y).")]
    [SerializeField] private Transform _rightHinge;
    [Tooltip("How far each half is folded when the book is shut, in degrees.")]
    [SerializeField] private float _closedAngle = 88f;
    [SerializeField] private float _openSeconds = 0.5f;
    [Tooltip("How quickly the open spread turns to face the reader.")]
    [SerializeField] private float _faceReaderSpeed = 8f;

    [Header("Reading")]
    [Tooltip("Player head (CenterEyeAnchor). Uses the main camera if empty.")]
    [SerializeField] private Transform _head;
    [Tooltip("Seconds the open book has to be looked at to read the left page.")]
    [SerializeField] private float _readSeconds = 2.5f;
    [SerializeField] private float _readMaxDistance = 1.5f;
    [Tooltip("How far off-centre the book can be in the player's view and still count as being read.")]
    [SerializeField] private float _readMaxAngle = 35f;

    [Header("Testing")]
    [Tooltip("The room's trigger volume (Room3Area). \"Test: Release from shelf\" floats the book to the middle of it when the player isn't inside.")]
    [SerializeField] private Collider _testRoomArea;

    public UnityEvent OnReleasedFromShelf;
    public UnityEvent OnOpened;
    public UnityEvent OnClosed;
    /// <summary>The player has read the left page. Wire to the Translate SpellSource.Learn.</summary>
    public UnityEvent OnLeftPageRead;

    public bool CanLevitate { get; private set; }
    public bool IsOnShelf { get; private set; } = true;
    public bool IsOpen { get; private set; }
    public bool HasReadLeftPage { get; private set; }

    private Rigidbody _rb;
    private Grabbable _grabbable;
    private Coroutine _hingeRoutine;
    private float _openAmount; // 0 = shut, 1 = flat open
    private float _readTimer;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _grabbable = GetComponentInChildren<Grabbable>();
    }

    private void Start()
    {
        // Waits on the shelf.
        _rb.isKinematic = true;
        _rb.useGravity = true;
        SetCollidersEnabled(false);
        SetOpenAmount(0f);
        if (_openSpread != null) _openSpread.gameObject.SetActive(false);
        if (_closedVisual != null) _closedVisual.SetActive(true);
    }

    private void OnEnable()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised += HandlePointerEvent;
    }

    private void OnDisable()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised -= HandlePointerEvent;
    }

    /// <summary>Wire to the Levitate SpellSource's OnSpellLearned. Lets the spell target the book.</summary>
    public void AllowLevitation()
    {
        if (CanLevitate) return;
        CanLevitate = true;
        SetCollidersEnabled(true);
        Debug.Log("[Book] The glowing book can be levitated now.");
    }

    /// <summary>Wire to the book's Levitatable.OnLevitated.</summary>
    public void ReleaseFromShelf()
    {
        if (!IsOnShelf) return;
        if (!CanLevitate)
        {
            Debug.Log("[Book] Levitated before Levitate was learned - ignored.");
            return;
        }
        TakeOffShelf("levitated");
    }

    /// <summary>
    /// Testing without a headset: does what the Levitate spell would do. The book floats down to
    /// the player (through Levitatable, so OnLevitated and ReleaseFromShelf run as in the real flow).
    /// If the player isn't inside Test Room Area (e.g. the rig is still at the start in the cave),
    /// it floats to the middle of the room instead.
    /// Still ignored until Levitate is learned: right-click SpellSource_Levitate > "Test: Learn spell" first.
    /// </summary>
    [ContextMenu("Test: Release from shelf")]
    private void TestReleaseFromShelf()
    {
        if (!Application.isPlaying) { Debug.Log("[Book] Enter Play mode to test."); return; }
        if (!IsOnShelf) { Debug.Log("[Book] Already off the shelf - ignored."); return; }
        if (!CanLevitate)
        {
            Debug.Log("[Book] Levitated before Levitate was learned - ignored.");
            return;
        }
        var levitatable = GetComponent<Levitatable>();
        if (levitatable == null) { ReleaseFromShelf(); return; }

        Transform target = Head();
        if (_testRoomArea != null && (target == null || !_testRoomArea.bounds.Contains(target.position)))
        {
            // A stand-in "head" in the middle of the room, looking at the book's wall.
            Bounds b = _testRoomArea.bounds;
            var stand = new GameObject("BookTest_RoomCentre").transform;
            stand.position = new Vector3(b.center.x, b.min.y + 0.5f + 1.6f, b.center.z);
            Vector3 toBook = Vector3.ProjectOnPlane(transform.position - stand.position, Vector3.up);
            if (toBook.sqrMagnitude > 0.01f) stand.rotation = Quaternion.LookRotation(toBook);
            Destroy(stand.gameObject, 30f);
            target = stand;
            Debug.Log("[Book] Player isn't in the room - floating the book to the middle of the room.");
        }
        if (target != null) levitatable.FloatTo(target);
        else ReleaseFromShelf();
    }

    private void TakeOffShelf(string how)
    {
        IsOnShelf = false;
        SetCollidersEnabled(true);
        _rb.isKinematic = false;
        Debug.Log($"[Book] Taken off the shelf ({how}).");
        OnReleasedFromShelf?.Invoke();
    }

    [ContextMenu("Test: Open")]
    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        _readTimer = 0f;
        if (_closedVisual != null) _closedVisual.SetActive(false);
        if (_openSpread != null)
        {
            _openSpread.gameObject.SetActive(true);
            FaceReader(instant: true);
        }
        AnimateHinges(1f);
        Debug.Log("[Book] Opened.");
        OnOpened?.Invoke();
    }

    [ContextMenu("Test: Close")]
    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        AnimateHinges(0f);
        Debug.Log("[Book] Closed.");
        OnClosed?.Invoke();
    }

    [ContextMenu("Test: Read left page")]
    private void TestRead()
    {
        if (!IsOpen) { Debug.Log("[Book] Read the left page while the book is closed - ignored."); return; }
        ReadLeftPage();
    }

    private void ReadLeftPage()
    {
        if (HasReadLeftPage) return;
        HasReadLeftPage = true;
        Debug.Log("[Book] Read the left page.");
        OnLeftPageRead?.Invoke();
    }

    private void HandlePointerEvent(PointerEvent evt)
    {
        if (evt.Type == PointerEventType.Select)
        {
            if (IsOnShelf) TakeOffShelf("grabbed");
            Open();
        }
        else if (evt.Type == PointerEventType.Unselect)
        {
            StartCoroutine(AfterRelease());
        }
    }

    // Wait a frame so the Grabbable has finished its own release (it restores the old
    // isKinematic), then close if nobody is holding it and make sure it falls.
    private IEnumerator AfterRelease()
    {
        yield return null;
        if (_grabbable != null && _grabbable.SelectingPointsCount > 0) yield break;
        _rb.isKinematic = false;
        Close();
    }

    private void LateUpdate()
    {
        if (!IsOpen || _openSpread == null) return;
        FaceReader(instant: false);

        if (HasReadLeftPage || _openAmount < 0.95f) return;
        Transform head = Head();
        if (head == null) return;
        Vector3 toBook = _openSpread.position - head.position;
        bool looking = toBook.magnitude <= _readMaxDistance && Vector3.Angle(head.forward, toBook) <= _readMaxAngle;
        _readTimer = looking ? _readTimer + Time.deltaTime : 0f;
        if (_readTimer >= _readSeconds) ReadLeftPage();
    }

    // The spread stays at the book but turns its pages towards the player's eyes.
    private void FaceReader(bool instant)
    {
        Transform head = Head();
        if (head == null) return;
        Vector3 away = _openSpread.position - head.position;
        if (away.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(away, Vector3.up);
        _openSpread.rotation = instant ? target : Quaternion.Slerp(_openSpread.rotation, target, 1f - Mathf.Exp(-_faceReaderSpeed * Time.deltaTime));
    }

    private void AnimateHinges(float target)
    {
        if (_hingeRoutine != null) StopCoroutine(_hingeRoutine);
        _hingeRoutine = StartCoroutine(HingeRoutine(target));
    }

    private IEnumerator HingeRoutine(float target)
    {
        float start = _openAmount;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _openSeconds))
        {
            SetOpenAmount(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }
        SetOpenAmount(target);
        if (target <= 0f)
        {
            if (_openSpread != null) _openSpread.gameObject.SetActive(false);
            if (_closedVisual != null) _closedVisual.SetActive(true);
        }
        _hingeRoutine = null;
    }

    private void SetOpenAmount(float amount)
    {
        _openAmount = amount;
        float angle = _closedAngle * (1f - amount);
        // Both halves fold away from the reader, so the book opens towards them.
        if (_leftHinge != null) _leftHinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        if (_rightHinge != null) _rightHinge.localRotation = Quaternion.Euler(0f, -angle, 0f);
    }

    private void SetCollidersEnabled(bool on)
    {
        if (_colliders == null) return;
        foreach (var c in _colliders) if (c != null) c.enabled = on;
    }

    private Transform Head()
    {
        if (_head != null) return _head;
        return Camera.main != null ? Camera.main.transform : null;
    }
}
