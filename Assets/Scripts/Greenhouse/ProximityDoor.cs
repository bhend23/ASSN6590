using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Opens one or more HingedDoor leaves the first time the player walks up to them.
/// Put it on the door's parent object; distance is measured on the floor from this object's position.
/// </summary>
public class ProximityDoor : MonoBehaviour
{
    [SerializeField] private HingedDoor[] _leaves;
    [Tooltip("Player head (OVRCameraRig/TrackingSpace/CenterEyeAnchor). Uses the main camera if empty.")]
    [SerializeField] private Transform _head;
    [Tooltip("How close (metres) the player has to be for the doors to open.")]
    [SerializeField] private float _openDistance = 1.8f;

    public UnityEvent OnOpened;
    public bool IsOpen { get; private set; }

    private void Update()
    {
        if (IsOpen) return;
        Transform head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
        if (head == null) return;
        Vector3 flat = transform.position - head.position;
        flat.y = 0f;
        if (flat.magnitude <= _openDistance) Open();
    }

    [ContextMenu("Test: Open")]
    public void Open()
    {
        if (IsOpen || !Application.isPlaying) return;
        IsOpen = true;
        foreach (var leaf in _leaves) if (leaf != null) leaf.Open();
        OnOpened?.Invoke();
    }
}
