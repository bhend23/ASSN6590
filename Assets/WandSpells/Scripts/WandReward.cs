using System.Collections;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The reward for escaping: once the EscapeDoor has finished opening, the wand flies in
/// through the doorway (playing the door's divine sound on a loop) and hovers in front of
/// the player until they grab it. On grab it locks onto that hand for good: the hand /
/// controller model is hidden, that hand's grab/ray interactors are turned off, and the
/// WandCaster is switched on so the player can draw spells with the trigger.
///
/// Put this on an always-active root object. The wand itself is a child (_wand) that
/// starts inactive and carries the ISDK Grabbable + grab interactables.
/// </summary>
public class WandReward : MonoBehaviour
{
    [Header("Trigger")]
    [SerializeField] private EscapeDoor _door;

    [Header("Wand")]
    [SerializeField] private GameObject _wand;
    [SerializeField] private Grabbable _grabbable;
    [Tooltip("ISDK interactable objects on the wand; turned off once it's locked to the hand.")]
    [SerializeField] private GameObject[] _grabInteractables;
    [SerializeField] private WandCaster _caster;

    [Header("Flight")]
    [Tooltip("Where the wand appears (outside, beyond the doorway).")]
    [SerializeField] private Transform _flyFrom;
    [Tooltip("Player head (CenterEyeAnchor). The wand hovers in front of it.")]
    [SerializeField] private Transform _head;
    [SerializeField] private float _flySeconds = 3.5f;
    [SerializeField] private float _hoverForward = 0.45f;
    [SerializeField] private float _hoverBelowHead = 0.35f;
    [SerializeField] private float _bobHeight = 0.03f;
    [SerializeField] private float _spinsDuringFlight = 2f;

    [Header("Sound (same clip the door plays)")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _clip;

    [Header("Hands")]
    [Tooltip("OVRCameraRig/TrackingSpace/LeftHandAnchor")]
    [SerializeField] private Transform _leftHandAnchor;
    [Tooltip("OVRCameraRig/TrackingSpace/RightHandAnchor")]
    [SerializeField] private Transform _rightHandAnchor;
    [Tooltip("Hand + controller models to hide when the wand locks to the left hand.")]
    [SerializeField] private GameObject[] _leftHideOnEquip;
    [SerializeField] private GameObject[] _rightHideOnEquip;
    [Tooltip("Wand pose relative to the hand anchor once it's locked on.")]
    [SerializeField] private Vector3 _heldLocalPosition = new Vector3(0f, -0.01f, -0.06f);
    [SerializeField] private Vector3 _heldLocalEuler = new Vector3(0f, 0f, 0f);

    public UnityEvent OnArrived;
    public UnityEvent OnEquipped;

    public bool IsEquipped { get; private set; }
    public bool HasArrived { get; private set; }

    private bool _summoned;

    private void Awake()
    {
        if (_wand != null) _wand.SetActive(false);
        if (_caster != null) _caster.enabled = false;
    }

    private void OnEnable()
    {
        if (_door != null) _door.OnOpened.AddListener(Summon);
        if (_grabbable != null) _grabbable.WhenPointerEventRaised += HandlePointerEvent;
    }

    private void OnDisable()
    {
        if (_door != null) _door.OnOpened.RemoveListener(Summon);
        if (_grabbable != null) _grabbable.WhenPointerEventRaised -= HandlePointerEvent;
    }

    /// <summary>Starts the fly-in. Called by the door's OnOpened (public so it can be tested).</summary>
    public void Summon()
    {
        if (_summoned || _wand == null) return;
        _summoned = true;
        StartCoroutine(FlyRoutine());
    }

    private Vector3 HoverPoint()
    {
        Vector3 flatForward = Vector3.ProjectOnPlane(_head.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
        flatForward.Normalize();
        return _head.position + flatForward * _hoverForward + Vector3.down * _hoverBelowHead;
    }

    private Quaternion HoverRotation()
    {
        // Tip points away from the player, handle offered towards them.
        Vector3 flatForward = Vector3.ProjectOnPlane(_head.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
        return Quaternion.LookRotation(flatForward.normalized, Vector3.up);
    }

    private IEnumerator FlyRoutine()
    {
        Vector3 start = _flyFrom != null ? _flyFrom.position : transform.position;
        _wand.transform.position = start;
        _wand.SetActive(true);

        if (_audioSource != null && _clip != null)
        {
            _audioSource.clip = _clip;
            _audioSource.loop = true;
            _audioSource.volume = 1f;
            _audioSource.Play();
        }

        float t = 0f;
        while (t < 1f && !IsEquipped)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, _flySeconds);
            float e = Mathf.SmoothStep(0f, 1f, t);
            Vector3 end = HoverPoint();
            // Arc up through the doorway, then swoop down to the player.
            Vector3 control = Vector3.Lerp(start, end, 0.5f) + Vector3.up * 0.6f;
            Vector3 a = Vector3.Lerp(start, control, e);
            Vector3 b = Vector3.Lerp(control, end, e);
            _wand.transform.position = Vector3.Lerp(a, b, e);
            Quaternion spin = Quaternion.AngleAxis((1f - e) * 360f * _spinsDuringFlight, Vector3.up);
            _wand.transform.rotation = spin * HoverRotation();
            MoveAudio();
            yield return null;
        }

        HasArrived = true;
        OnArrived?.Invoke();

        // Hover and bob until grabbed. While the player is holding it the Grabbable moves it.
        float phase = 0f;
        while (!IsEquipped)
        {
            if (_grabbable == null || _grabbable.SelectingPointsCount == 0)
            {
                phase += Time.deltaTime;
                Vector3 target = HoverPoint() + Vector3.up * Mathf.Sin(phase * 2f) * _bobHeight;
                _wand.transform.position = Vector3.Lerp(_wand.transform.position, target, Time.deltaTime * 4f);
                _wand.transform.rotation = Quaternion.Slerp(_wand.transform.rotation, HoverRotation(), Time.deltaTime * 4f);
            }
            MoveAudio();
            yield return null;
        }
    }

    private void MoveAudio()
    {
        if (_audioSource != null) _audioSource.transform.position = _wand.transform.position;
    }

    private void HandlePointerEvent(PointerEvent evt)
    {
        if (evt.Type == PointerEventType.Select && !IsEquipped) StartCoroutine(EquipRoutine());
    }

    private IEnumerator EquipRoutine()
    {
        IsEquipped = true;
        // Let ISDK finish processing the select before we tear the grab down.
        yield return null;

        bool left = ClosestHandIsLeft();
        Transform anchor = left ? _leftHandAnchor : _rightHandAnchor;

        if (_grabInteractables != null)
            foreach (var go in _grabInteractables) if (go != null) go.SetActive(false);
        if (_grabbable != null) _grabbable.enabled = false;
        var rb = _wand.GetComponent<Rigidbody>();
        if (rb != null)
        {
            // Interpolation would keep writing the old world pose back and fight the parenting.
            rb.interpolation = RigidbodyInterpolation.None;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
        }
        foreach (var col in _wand.GetComponentsInChildren<Collider>()) col.enabled = false;

        _wand.transform.SetParent(anchor, false);
        _wand.transform.localPosition = _heldLocalPosition;
        _wand.transform.localRotation = Quaternion.Euler(_heldLocalEuler);

        foreach (var go in left ? _leftHideOnEquip : _rightHideOnEquip)
            if (go != null) go.SetActive(false);

        if (_caster != null)
        {
            _caster.Controller = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
            _caster.enabled = true;
        }

        OVRInput.SetControllerVibration(1f, 0.6f, left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch);
        Debug.Log($"[Wand] Locked to the {(left ? "left" : "right")} hand.");
        OnEquipped?.Invoke();

        // Fade the summoning sound out.
        if (_audioSource != null)
        {
            float v = _audioSource.volume;
            for (float f = 0f; f < 1f; f += Time.deltaTime / 0.75f)
            {
                _audioSource.volume = Mathf.Lerp(v, 0f, f);
                yield return null;
            }
            _audioSource.Stop();
        }
        yield return new WaitForSeconds(0.1f);
        OVRInput.SetControllerVibration(0f, 0f, left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch);
    }

    private bool ClosestHandIsLeft()
    {
        if (_leftHandAnchor == null) return false;
        if (_rightHandAnchor == null) return true;
        Vector3 p = _wand.transform.position;
        return Vector3.Distance(_leftHandAnchor.position, p) < Vector3.Distance(_rightHandAnchor.position, p);
    }
}
