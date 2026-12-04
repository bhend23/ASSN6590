using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The finished potion bottle. Grab it and bring it to your mouth to drink it.
/// Put it on a grabbable bottle that starts hidden (unchecked in the Inspector); turn it on from
/// PotionCauldron's On Solved event (+, drag the bottle in, pick GameObject > SetActive, tick the box).
///
/// Testing without a headset: right-click this component while playing and pick "Drink".
/// </summary>
public class DrinkablePotion : MonoBehaviour
{
    [Tooltip("Player head (OVRCameraRig/TrackingSpace/CenterEyeAnchor).")]
    [SerializeField] private Transform _head;
    [Tooltip("How close (metres) the bottle has to get to the face to count as drinking.")]
    [SerializeField] private float _drinkDistance = 0.15f;
    [Tooltip("Optional gulp sound. Put the AudioSource somewhere that stays active (not on the bottle).")]
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _drinkClip;

    /// <summary>Wire this to PotionDoor.Unlock.</summary>
    public UnityEvent OnDrunk;

    public bool IsDrunk { get; private set; }

    private void Update()
    {
        if (IsDrunk || _head == null) return;
        // Aim a little below the eyes, where the mouth is.
        Vector3 mouth = _head.position - _head.up * 0.08f;
        if (Vector3.Distance(transform.position, mouth) <= _drinkDistance) Drink();
    }

    [ContextMenu("Drink")]
    public void Drink()
    {
        if (IsDrunk || !Application.isPlaying) return;
        IsDrunk = true;
        if (_audio != null && _drinkClip != null) _audio.PlayOneShot(_drinkClip);
        OVRInput.SetControllerVibration(0.6f, 0.6f, OVRInput.Controller.LTouch);
        OVRInput.SetControllerVibration(0.6f, 0.6f, OVRInput.Controller.RTouch);
        Invoke(nameof(StopHaptics), 0.3f);
        Debug.Log("[Potion] Drank the potion.");
        OnDrunk?.Invoke();
        // Hide the bottle a moment later (after the haptics stop).
        Invoke(nameof(Hide), 0.35f);
    }

    private void StopHaptics()
    {
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
    }

    private void Hide() => gameObject.SetActive(false);
}
