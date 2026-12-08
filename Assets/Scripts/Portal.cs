using System.Collections;
using Oculus.Interaction.Locomotion;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A swirling portal. Walk into it (your head passes through the disc) and you are teleported to
/// Destination, facing the way Destination faces.
///
/// The portal stands in the local XY plane (walk through it along local Z). If Appear On is set,
/// the portal stays hidden until that door has finished opening, then grows into view.
///
/// Testing without a headset: right-click this component while playing and pick "Teleport".
/// </summary>
public class Portal : MonoBehaviour
{
    [Header("Where it goes")]
    [Tooltip("Arrival point: the player's feet land here, facing this transform's forward.")]
    [SerializeField] private Transform _destination;
    [Tooltip("The Interaction SDK locomotor (OVRCameraRig/.../PlayerController). Teleports go through it\n" +
             "so the character controller moves with the player.")]
    [SerializeField] private FirstPersonLocomotor _locomotor;
    [Tooltip("Player head (OVRCameraRig/TrackingSpace/CenterEyeAnchor).")]
    [SerializeField] private Transform _head;

    [Header("Trigger")]
    [Tooltip("Half the portal's width and height (metres), measured from the Visual's centre.")]
    [SerializeField] private Vector2 _halfSize = new Vector2(0.65f, 1.05f);
    [Tooltip("How close to the disc (metres, front or back) the head must be to count as walking in.")]
    [SerializeField] private float _depth = 0.3f;

    [Header("Look")]
    [Tooltip("Everything visible about the portal. Hidden until Appear On opens, if that is set.")]
    [SerializeField] private Transform _visual;
    [Tooltip("Spun slowly around its forward axis for the swirl.")]
    [SerializeField] private Transform _swirl;
    [SerializeField] private float _swirlDegreesPerSecond = 90f;
    [Tooltip("Optional: the portal only appears once this door has opened.")]
    [SerializeField] private EscapeDoor _appearOn;
    [SerializeField] private float _appearSeconds = 1.5f;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _teleportClip;

    public UnityEvent OnTeleported;

    public bool IsOpen { get; private set; }

    private Vector3 _visualScale;
    private float _cooldownUntil;

    private void Awake()
    {
        if (_visual != null) _visualScale = _visual.localScale;
        if (_appearOn != null && !_appearOn.IsOpen)
        {
            if (_visual != null) _visual.gameObject.SetActive(false);
        }
        else IsOpen = true;
    }

    private void OnEnable()
    {
        if (_appearOn != null) _appearOn.OnOpened.AddListener(Appear);
    }

    private void OnDisable()
    {
        if (_appearOn != null) _appearOn.OnOpened.RemoveListener(Appear);
    }

    public void Appear()
    {
        if (IsOpen) return;
        StartCoroutine(AppearRoutine());
    }

    private IEnumerator AppearRoutine()
    {
        if (_visual != null)
        {
            _visual.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _appearSeconds))
            {
                _visual.localScale = _visualScale * Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            _visual.localScale = _visualScale;
        }
        IsOpen = true;
        Debug.Log("[Portal] Open.");
    }

    private void Update()
    {
        if (_swirl != null && (_visual == null || _visual.gameObject.activeInHierarchy))
            _swirl.Rotate(0f, 0f, _swirlDegreesPerSecond * Time.deltaTime, Space.Self);

        if (!IsOpen || _head == null || Time.time < _cooldownUntil) return;
        Vector3 centre = _visual != null ? _visual.position : transform.position;
        Vector3 local = Quaternion.Inverse(transform.rotation) * (_head.position - centre);
        if (Mathf.Abs(local.z) <= _depth && Mathf.Abs(local.x) <= _halfSize.x && Mathf.Abs(local.y) <= _halfSize.y)
            Teleport();
    }

    [ContextMenu("Teleport")]
    public void Teleport()
    {
        if (_destination == null || !Application.isPlaying) return;
        _cooldownUntil = Time.time + 1f;

        Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(_destination.forward, Vector3.up), Vector3.up);
        if (_locomotor != null)
        {
            _locomotor.HandleLocomotionEvent(new LocomotionEvent(0, new Pose(_destination.position, facing),
                LocomotionEvent.TranslationType.Absolute, LocomotionEvent.RotationType.Absolute));
        }
        else if (_head != null)
        {
            // No locomotor: move the whole rig so the head lands above the destination.
            Transform rig = _head.root;
            Vector3 headFlat = Vector3.ProjectOnPlane(_head.position - rig.position, Vector3.up);
            rig.position = _destination.position - headFlat;
        }

        if (_audio != null && _teleportClip != null) _audio.PlayOneShot(_teleportClip);
        Debug.Log($"[Portal] Teleported to {_destination.name}.");
        OnTeleported?.Invoke();
    }
}
