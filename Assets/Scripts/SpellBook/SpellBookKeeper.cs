using System.Collections;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// How the spellbook is found, kept and carried.
///
/// On the desk: the book stays exactly where it was placed. Looking at its open Lumos page from
/// close by for a couple of seconds reads it and teaches Lumos (through the Lumos SpellSource,
/// which shows the "New spell learned" message and then calls SpellBook.Learn).
///
/// Picking it up also teaches Lumos and makes it the player's book for the rest of the game:
/// the page tabs appear, and from then on
///  - let go near the hip holster: it snaps into the holster and rides along;
///  - let go anywhere else: it falls, then floats back to the holster after a moment;
///  - walk away from it: it floats back straight away.
///
/// Testing: right-click while playing and pick "Test: Read book", "Test: Pick up book" or
/// "Test: Drop book".
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class SpellBookKeeper : MonoBehaviour
{
    public enum BookState { OnDesk, Held, Holstered, Loose, Returning }

    [SerializeField] private Grabbable _grabbable;
    [SerializeField] private BookHolster _holster;
    [SerializeField] private SpellBookPages _pages;
    [Tooltip("SpellSource for Lumos. Its OnSpellLearned goes to SpellBook.Learn.")]
    [SerializeField] private SpellSource _lumosSource;
    [SerializeField] private Transform _head;

    [Header("Reading on the desk")]
    [Tooltip("Middle of the Lumos page.")]
    [SerializeField] private Transform _readPoint;
    [SerializeField] private float _readDistance = 1.3f;
    [Tooltip("How directly the player must look at the page, in degrees.")]
    [SerializeField] private float _readAngle = 28f;
    [SerializeField] private float _readSeconds = 2f;

    [Header("Carrying")]
    [Tooltip("Let go closer than this to the holster and the book snaps into it.")]
    [SerializeField] private float _snapDistance = 0.35f;
    [Tooltip("Seconds a dropped book lies before floating back.")]
    [SerializeField] private float _returnDelay = 1.5f;
    [Tooltip("If the player gets this far from a dropped book, it comes back at once.")]
    [SerializeField] private float _leftBehindDistance = 2.5f;
    [SerializeField] private float _returnSeconds = 1f;
    [SerializeField] private float _snapSeconds = 0.2f;
    [Tooltip("Size of the book in the holster (1 = full size).")]
    [SerializeField] private float _holsterScale = 0.55f;
    [Tooltip("Shown only once the book is the player's (page tabs).")]
    [SerializeField] private GameObject[] _showWhenOwned;
    [Tooltip("The player's body colliders; the book never pushes against them.")]
    [SerializeField] private Collider[] _playerColliders;

    public UnityEvent OnPickedUp;
    public UnityEvent OnHolstered;

    public BookState State { get; private set; } = BookState.OnDesk;
    public bool IsOwned { get; private set; }

    private Rigidbody _rb;
    private Vector3 _fullScale;
    private float _readTimer;
    private float _looseTime;
    private Coroutine _moveRoutine;

    private Transform Head => _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.isKinematic = true;
        _rb.useGravity = true;
        _fullScale = transform.localScale;
        SetOwnedVisuals(false);

        var mine = GetComponentsInChildren<Collider>(true);
        if (_playerColliders != null)
            foreach (var p in _playerColliders)
                if (p != null) foreach (var c in mine) Physics.IgnoreCollision(c, p, true);
    }

    private void OnEnable()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised += HandlePointerEvent;
    }

    private void OnDisable()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised -= HandlePointerEvent;
    }

    private void Update()
    {
        if (State == BookState.OnDesk) UpdateReading();
        else if (State == BookState.Loose) UpdateLoose();
    }

    private void LateUpdate()
    {
        if (State != BookState.Holstered || _holster == null) return;
        _holster.Refresh();
        transform.SetPositionAndRotation(_holster.transform.position, _holster.transform.rotation);
    }

    // ---------- Reading ----------

    private void UpdateReading()
    {
        Transform head = Head;
        if (head == null || _readPoint == null || LumosLearned()) return;
        Vector3 toPage = _readPoint.position - head.position;
        bool reading = toPage.magnitude <= _readDistance && Vector3.Angle(head.forward, toPage) <= _readAngle;
        _readTimer = reading ? _readTimer + Time.deltaTime : Mathf.Max(0f, _readTimer - Time.deltaTime);
        if (_readTimer >= _readSeconds) LearnLumos();
    }

    private bool LumosLearned()
    {
        if (_lumosSource != null) return _lumosSource.IsLearned;
        return SpellBook.Instance != null && SpellBook.Instance.IsLearned("Lumos");
    }

    private void LearnLumos()
    {
        if (_lumosSource != null) _lumosSource.Learn();
        else if (SpellBook.Instance != null) SpellBook.Instance.Learn("Lumos");
    }

    [ContextMenu("Test: Read book")]
    private void TestRead()
    {
        if (!Application.isPlaying) { Debug.Log("[SpellBookKeeper] Enter Play mode first."); return; }
        LearnLumos();
    }

    // ---------- Grabbing ----------

    private void HandlePointerEvent(PointerEvent evt)
    {
        if (evt.Type == PointerEventType.Select) PickedUp();
        else if (evt.Type == PointerEventType.Unselect && isActiveAndEnabled) StartCoroutine(AfterRelease());
    }

    private void PickedUp()
    {
        StopMove();
        TakeOwnership();
        State = BookState.Held;
        transform.localScale = _fullScale;
        if (_pages != null) _pages.ButtonsEnabled = true;
    }

    private void TakeOwnership()
    {
        LearnLumos();
        if (IsOwned) return;
        IsOwned = true;
        SetOwnedVisuals(true);
        if (_pages != null) _pages.TurningEnabled = true;
        Debug.Log("[SpellBookKeeper] The spellbook is the player's now.");
        OnPickedUp?.Invoke();
    }

    // Wait a frame so the Grabbable finishes its own release first.
    private IEnumerator AfterRelease()
    {
        yield return null;
        if (_grabbable != null && _grabbable.SelectingPointsCount > 0) yield break;
        if (_pages != null) _pages.ButtonsEnabled = false;
        if (_holster != null)
        {
            _holster.Refresh();
            if (Vector3.Distance(transform.position, _holster.transform.position) <= _snapDistance)
            {
                MoveToHolster(_snapSeconds, 0f);
                yield break;
            }
        }
        Drop();
    }

    private void Drop()
    {
        StopMove();
        State = BookState.Loose;
        _looseTime = 0f;
        _rb.isKinematic = false;
        _rb.useGravity = true;
    }

    private void UpdateLoose()
    {
        _looseTime += Time.deltaTime;
        Transform head = Head;
        bool leftBehind = head != null && Vector3.Distance(head.position, transform.position) > _leftBehindDistance;
        bool fellOut = transform.position.y < -5f;
        if (leftBehind || fellOut || _looseTime >= _returnDelay) MoveToHolster(_returnSeconds, 0.25f);
    }

    // ---------- Holster ----------

    private void MoveToHolster(float seconds, float arc)
    {
        if (_holster == null) { Debug.LogWarning("[SpellBookKeeper] No holster set.", this); return; }
        StopMove();
        _rb.isKinematic = true;
        State = BookState.Returning;
        _moveRoutine = StartCoroutine(FloatToHolster(seconds, arc));
    }

    private IEnumerator FloatToHolster(float seconds, float arc)
    {
        Vector3 p0 = transform.position;
        Quaternion r0 = transform.rotation;
        Vector3 s0 = transform.localScale;
        Vector3 s1 = _fullScale * _holsterScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
        {
            _holster.Refresh();
            float e = Mathf.SmoothStep(0f, 1f, t);
            Vector3 p = Vector3.Lerp(p0, _holster.transform.position, e) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * arc);
            transform.SetPositionAndRotation(p, Quaternion.Slerp(r0, _holster.transform.rotation, e));
            transform.localScale = Vector3.Lerp(s0, s1, e);
            yield return null;
        }
        transform.localScale = s1;
        _moveRoutine = null;
        State = BookState.Holstered;
        OnHolstered?.Invoke();
    }

    private void StopMove()
    {
        if (_moveRoutine != null) { StopCoroutine(_moveRoutine); _moveRoutine = null; }
    }

    private void SetOwnedVisuals(bool on)
    {
        if (_showWhenOwned == null) return;
        foreach (var go in _showWhenOwned) if (go != null) go.SetActive(on);
    }

    [ContextMenu("Test: Pick up book")]
    private void TestPickUp()
    {
        if (!Application.isPlaying) { Debug.Log("[SpellBookKeeper] Enter Play mode first."); return; }
        // No hand in the editor: take the book, then let it go far from the hip so it floats back.
        TakeOwnership();
        MoveToHolster(_returnSeconds, 0.25f);
    }

    [ContextMenu("Test: Drop book")]
    private void TestDrop()
    {
        if (!Application.isPlaying) { Debug.Log("[SpellBookKeeper] Enter Play mode first."); return; }
        if (!IsOwned) { Debug.Log("[SpellBookKeeper] Pick the book up first."); return; }
        Transform head = Head;
        StopMove();
        transform.localScale = _fullScale;
        if (head != null)
            transform.position = head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 0.5f + Vector3.down * 0.3f;
        Drop();
    }
}
