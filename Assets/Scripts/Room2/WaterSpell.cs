using UnityEngine;

/// <summary>
/// The Water spell (Aguamenti). Draw the rune (W) and say "aguamenti"; the wand's SpellCaster then
/// calls Arm(). Point the wand at an empty cauldron (CauldronWater) to fill it, or at the greenhouse
/// pot (GrowingPlant) to water it.
///
/// Hook-up: none on the wand side - SpellCaster has a reference to this component. (It must NOT be
/// wired to WandCaster.OnGestureRecognized, or drawing W would skip the learned check and the word.)
/// Testing without a headset: right-click the CauldronWater component while playing and pick "Fill",
/// or the SpellCaster and pick "Test: Cast Water".
/// </summary>
public class WaterSpell : MonoBehaviour
{
    [Tooltip("The wand tip (same Transform as WandCaster's Tip).")]
    [SerializeField] private Transform _tip;
    public OVRInput.Controller Controller = OVRInput.Controller.RTouch;

    [SerializeField] private float _armedSeconds = 8f;
    [SerializeField] private float _maxDistance = 6f;
    [SerializeField] private float _aimRadius = 0.3f;
    [Tooltip("How far off the wand's line (degrees) a target may be and still get watered.")]
    [SerializeField] private float _aimCone = 12f;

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

    /// <summary>Called by SpellCaster when Water is cast: aim at a cauldron or the pot.</summary>
    public void Arm()
    {
        IsArmed = true;
        _armedUntil = Time.time + _armedSeconds;
        if (_armedGlow != null) _armedGlow.SetActive(true);
        if (_audio != null && _armClip != null) _audio.PlayOneShot(_armClip);
        Debug.Log("[Water] Ready - point the wand at the cauldron or the pot.");
        Update(); // already pointing at something? water it straight away
    }

    private void Update()
    {
        if (!IsArmed) return;
        if (Time.time > _armedUntil) { Disarm(); return; }
        if (_tip == null) return;

        var cauldron = SpellAim.Find<CauldronWater>(_tip, _maxDistance, _aimCone, _aimRadius);
        if (cauldron != null && !cauldron.IsFilled)
        {
            if (SpellVfx.Main != null) SpellVfx.Main.Bolt("Water", SpellAim.Center(cauldron));
            cauldron.Fill();
            Done();
            return;
        }
        var plant = SpellAim.Find<GrowingPlant>(_tip, _maxDistance, _aimCone, _aimRadius);
        if (plant != null && !plant.IsWatered)
        {
            if (SpellVfx.Main != null) SpellVfx.Main.Bolt("Water", SpellAim.Center(plant));
            plant.ReceiveWater();
            Done();
        }
    }

    private void Done()
    {
        OVRInput.SetControllerVibration(0.3f, 0.3f, Controller);
        Invoke(nameof(StopHaptics), 0.3f);
        Disarm();
    }

    public void Disarm()
    {
        IsArmed = false;
        if (_armedGlow != null) _armedGlow.SetActive(false);
    }

    private void StopHaptics() => OVRInput.SetControllerVibration(0f, 0f, Controller);
}
