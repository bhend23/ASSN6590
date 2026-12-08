using UnityEngine;

/// <summary>
/// An invisible holster on the player's hip. It follows the head: a set distance below it and to
/// the side, turning with the player's facing (smoothed, so glancing around doesn't swing it).
/// SpellBookKeeper snaps the book here and floats it back here.
/// </summary>
public class BookHolster : MonoBehaviour
{
    [SerializeField] private Transform _head;
    [Tooltip("The rig's TrackingSpace; its height is the floor. Optional.")]
    [SerializeField] private Transform _floor;
    [Tooltip("Metres below the eyes.")]
    [SerializeField] private float _drop = 0.62f;
    [Tooltip("Metres to the side (negative = left).")]
    [SerializeField] private float _side = -0.24f;
    [SerializeField] private float _forward = 0.06f;
    [Tooltip("Never lower than this above the floor (for seated play).")]
    [SerializeField] private float _minHeight = 0.45f;
    [Tooltip("How quickly the holster turns to follow the body (per second).")]
    [SerializeField] private float _turnFollow = 4f;
    [Tooltip("Rotation of the book in the holster, relative to the body.")]
    [SerializeField] private Vector3 _bookEuler = new Vector3(0f, 0f, 80f);

    private float _yaw;
    private bool _hasYaw;
    private int _lastFrame = -1;

    public Transform Head => _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);

    private void LateUpdate() => Refresh();

    /// <summary>Brings the holster up to date this frame (safe to call more than once).</summary>
    public void Refresh()
    {
        if (_lastFrame == Time.frameCount) return;
        Transform head = Head;
        if (head == null) return;
        _lastFrame = Time.frameCount;

        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up);
        float targetYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        _yaw = _hasYaw ? Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-_turnFollow * Time.deltaTime)) : targetYaw;
        _hasYaw = true;

        Quaternion body = Quaternion.Euler(0f, _yaw, 0f);
        Vector3 pos = head.position + Vector3.down * _drop + body * new Vector3(_side, 0f, _forward);
        if (_floor != null) pos.y = Mathf.Max(pos.y, _floor.position.y + _minHeight);
        transform.SetPositionAndRotation(pos, body * Quaternion.Euler(_bookEuler));
    }
}
