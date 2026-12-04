using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Room 2's exit door. Walk up to it before drinking the potion and a message tells you
/// what you need ("Only the unseen may pass..."). After drinking (DrinkablePotion.OnDrunk -> Unlock),
/// walking up to it swings it open.
///
/// Put this on the door; its pivot must be on the hinge edge (same as EscapeDoor).
/// </summary>
public class PotionDoor : MonoBehaviour
{
    [Tooltip("Player head (OVRCameraRig/TrackingSpace/CenterEyeAnchor).")]
    [SerializeField] private Transform _head;
    [Tooltip("How close (metres) the player has to be for the door to react.")]
    [SerializeField] private float _reactDistance = 1.5f;

    [Header("Locked message")]
    [Tooltip("A TextMeshPro text near the door. Hidden until the player walks up while locked.")]
    [SerializeField] private TMP_Text _message;
    [SerializeField] private string _lockedText = "Only the unseen may pass...";

    [Header("Opening")]
    [SerializeField] private float _openAngle = -90f;
    [SerializeField] private float _openSeconds = 3f;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _openClip;

    [Header("Invisible effect (optional)")]
    [Tooltip("Things to hide once the potion is drunk, e.g. the hand/controller models, so you feel invisible.\nLeave empty if unsure: never put the wand hand here.")]
    [SerializeField] private GameObject[] _hideWhenInvisible;

    public UnityEvent OnOpened;

    public bool IsUnlocked { get; private set; }
    public bool IsOpen { get; private set; }
    private bool _opening;

    private void Start()
    {
        if (_message != null) _message.gameObject.SetActive(false);
    }

    /// <summary>Wire DrinkablePotion.OnDrunk to this.</summary>
    [ContextMenu("Unlock")]
    public void Unlock()
    {
        IsUnlocked = true;
        foreach (var go in _hideWhenInvisible) if (go != null) go.SetActive(false);
        if (_message != null) _message.gameObject.SetActive(false);
        Debug.Log("[Door] Unlocked - walk up to the door.");
    }

    private void Update()
    {
        if (IsOpen || _opening || _head == null) return;
        Vector3 flat = transform.position - _head.position;
        flat.y = 0f;
        bool near = flat.magnitude <= _reactDistance;

        if (!IsUnlocked)
        {
            if (_message != null)
            {
                _message.text = _lockedText;
                _message.gameObject.SetActive(near);
            }
            return;
        }

        if (near) StartCoroutine(OpenRoutine());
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
        OnOpened?.Invoke();
    }
}
