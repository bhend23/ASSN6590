using UnityEngine;

/// <summary>
/// Makes a room's Lumos work only while the player is standing in that room, so drawing the
/// Lumos rune in Room 1 doesn't also light Room 2.
///
/// Put this on an object with a Box Collider (Is Trigger ON) that covers the whole room.
/// Wire WandCaster's "On Gesture Recognized" to RoomLumos > OnGesture
/// (NOT straight to this room's LumosRoomLighting).
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RoomLumos : MonoBehaviour
{
    [Tooltip("This room's LumosRoomLighting.")]
    [SerializeField] private LumosRoomLighting _lighting;
    [Tooltip("Player head (OVRCameraRig/TrackingSpace/CenterEyeAnchor).")]
    [SerializeField] private Transform _head;
    [SerializeField] private string _lumosRune = "L";

    private BoxCollider _area;

    private void Awake()
    {
        _area = GetComponent<BoxCollider>();
        _area.isTrigger = true;
    }

    public void OnGesture(string gesture, float probability)
    {
        if (gesture != _lumosRune || _lighting == null || _head == null) return;
        if (_area.bounds.Contains(_head.position)) _lighting.CastLumos();
    }
}
