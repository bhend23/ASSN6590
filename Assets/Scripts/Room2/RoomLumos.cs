using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes a room's Lumos work only while the player is standing in that room, so casting Lumos in
/// one room doesn't also light another.
///
/// Put this on an object with a Box Collider (Is Trigger ON) that covers the whole room and point
/// it at the room's LumosRoomLighting. The SpellCaster (on the wand) finds every RoomLumos by itself
/// and calls TryCast() when Lumos is cast - nothing needs wiring to the wand.
/// Also used to tell which room the player is in (Contains), e.g. Alohomora only counts in the classroom.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RoomLumos : MonoBehaviour
{
    [Tooltip("This room's LumosRoomLighting.")]
    [SerializeField] private LumosRoomLighting _lighting;
    [Tooltip("Player head (OVRCameraRig/TrackingSpace/CenterEyeAnchor).")]
    [SerializeField] private Transform _head;

    /// <summary>Every enabled RoomLumos in the scene.</summary>
    public static readonly List<RoomLumos> All = new List<RoomLumos>();

    public LumosRoomLighting Lighting => _lighting;
    private BoxCollider _area;

    private void Awake()
    {
        _area = GetComponent<BoxCollider>();
        _area.isTrigger = true;
    }

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    /// <summary>True if the point is inside this room (optionally counting a margin around it, in metres).</summary>
    public bool Contains(Vector3 point, float margin = 0f)
    {
        if (_area == null) _area = GetComponent<BoxCollider>();
        Bounds b = _area.bounds;
        if (margin > 0f) b.Expand(margin * 2f);
        return b.Contains(point);
    }

    /// <summary>Lights the room if the player is in it and it is still dark. Returns true if it lit.</summary>
    public bool TryCast(Transform head = null)
    {
        Transform h = head != null ? head : _head;
        if (_lighting == null || h == null || _lighting.IsLit || !Contains(h.position)) return false;
        _lighting.CastLumos();
        return true;
    }
}
