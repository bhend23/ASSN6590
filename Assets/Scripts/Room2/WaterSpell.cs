using UnityEngine;

/// <summary>
/// The Water spell (Aguamenti). Draw the rune (default "Zigzag", like waves), then point the
/// wand at an empty cauldron (anything with CauldronWater) to fill it.
///
/// Hook-up: in WandCaster's "On Gesture Recognized" list, click +, drag in the object that has
/// this component and pick WaterSpell > OnGesture (under "Dynamic string, float").
/// Testing without a headset: right-click the CauldronWater component while playing and pick "Fill".
/// </summary>
public class WaterSpell : MonoBehaviour
{
    [Tooltip("The wand tip (same Transform as WandCaster's Tip).")]
    [SerializeField] private Transform _tip;
    public OVRInput.Controller Controller = OVRInput.Controller.RTouch;

    [Tooltip("Gesture name that casts Water. 'Zigzag' is already in the wand's gesture file.")]
    [SerializeField] private string _rune = "Zigzag";
    [SerializeField] private float _armedSeconds = 8f;
    [SerializeField] private float _maxDistance = 6f;
    [SerializeField] private float _aimRadius = 0.3f;

    [Header("Feedback (optional)")]
    [Tooltip("Shown at the wand tip while the spell is ready (e.g. a blue water glow).")]
    [SerializeField] private GameObject _armedGlow;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _armClip;

    public bool IsArmed { get; private set; }
    private float _armedUntil;

    private void Awake()
    {
        if (_armedGlow != null) _armedGlow.SetActive(false);
    }

    /// <summary>Wire to WandCaster.OnGestureRecognized.</summary>
    public void OnGesture(string gesture, float probability)
    {
        if (gesture != _rune) return;
        IsArmed = true;
        _armedUntil = Time.time + _armedSeconds;
        if (_armedGlow != null) _armedGlow.SetActive(true);
        if (_audio != null && _armClip != null) _audio.PlayOneShot(_armClip);
        Debug.Log("[Water] Ready - point the wand at the cauldron.");
    }

    private void Update()
    {
        if (!IsArmed) return;
        if (Time.time > _armedUntil) { Disarm(); return; }
        if (_tip == null) return;

        if (Physics.SphereCast(_tip.position, _aimRadius, _tip.forward, out RaycastHit hit, _maxDistance,
                               ~0, QueryTriggerInteraction.Ignore))
        {
            var cauldron = hit.collider.GetComponentInParent<CauldronWater>();
            if (cauldron != null && !cauldron.IsFilled)
            {
                cauldron.Fill();
                OVRInput.SetControllerVibration(0.3f, 0.3f, Controller);
                Invoke(nameof(StopHaptics), 0.3f);
                Disarm();
            }
        }
    }

    private void Disarm()
    {
        IsArmed = false;
        if (_armedGlow != null) _armedGlow.SetActive(false);
    }

    private void StopHaptics() => OVRInput.SetControllerVibration(0f, 0f, Controller);
}
