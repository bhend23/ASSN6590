using UnityEngine;

/// <summary>
/// The Levitate spell. Draw the rune (V) and say "levitate"; the wand's SpellCaster then calls
/// Arm(). Point the wand at a Levitatable object (it lights up) and hold it there for a moment:
/// the object floats down to you.
///
/// Hook-up: none on the wand side - SpellCaster has a reference to this component. (It must NOT be
/// wired to WandCaster.OnGestureRecognized, or drawing V would skip the learned check and the word.)
///
/// Testing without a headset: press Play, right-click this component and pick
/// "Test: levitate nearest", which pulls the closest Levitatable to the player.
/// </summary>
public class LevitateSpell : MonoBehaviour
{
    [Header("Wand")]
    [Tooltip("The wand tip (same Transform as WandCaster's Tip).")]
    [SerializeField] private Transform _tip;
    [Tooltip("Player head (OVRCameraRig/TrackingSpace/CenterEyeAnchor).")]
    [SerializeField] private Transform _head;
    public OVRInput.Controller Controller = OVRInput.Controller.RTouch;

    [Header("Spell")]
    [Tooltip("Seconds the spell stays ready to aim after it is cast.")]
    [SerializeField] private float _armedSeconds = 8f;
    [Tooltip("Seconds the wand must stay on a target before it floats.")]
    [SerializeField] private float _aimHoldSeconds = 0.4f;
    [SerializeField] private float _maxDistance = 20f;
    [Tooltip("How forgiving the aim is (radius of the aiming beam, metres).")]
    [SerializeField] private float _aimRadius = 0.25f;

    [Header("Feedback (optional)")]
    [Tooltip("Shown at the wand tip while the spell is ready (e.g. a soft blue glow).")]
    [SerializeField] private GameObject _armedGlow;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _armClip;
    [SerializeField] private AudioClip _castClip;

    public bool IsArmed { get; private set; }

    private float _armedUntil;
    private Levitatable _aimed;
    private float _aimedSince;

    private void Awake()
    {
        if (_armedGlow != null) _armedGlow.SetActive(false);
    }

    /// <summary>Called by SpellCaster when Levitate is cast: aim at something to pull it down.</summary>
    public void Arm()
    {
        IsArmed = true;
        _armedUntil = Time.time + _armedSeconds;
        if (_armedGlow != null) _armedGlow.SetActive(true);
        Play(_armClip);
        Debug.Log("[Levitate] Ready - point the wand at something high up.");
    }

    private void Update()
    {
        if (!IsArmed) return;
        if (Time.time > _armedUntil) { Disarm(); return; }
        if (_tip == null) return;

        Levitatable hit = null;
        if (Physics.SphereCast(_tip.position, _aimRadius, _tip.forward, out RaycastHit info, _maxDistance,
                               ~0, QueryTriggerInteraction.Ignore))
            hit = info.collider.GetComponentInParent<Levitatable>();
        if (hit != null && hit.IsFloating) hit = null;

        if (hit != _aimed)
        {
            if (_aimed != null) _aimed.SetHighlighted(false);
            _aimed = hit;
            _aimedSince = Time.time;
            if (_aimed != null) _aimed.SetHighlighted(true);
        }

        if (_aimed != null && Time.time - _aimedSince >= _aimHoldSeconds) Cast(_aimed);
    }

    private void Cast(Levitatable target)
    {
        Debug.Log($"[Levitate] Pulling down {target.name}.");
        if (SpellVfx.Main != null) SpellVfx.Main.Bolt("Levitate", SpellAim.Center(target));
        target.FloatTo(_head);
        Play(_castClip);
        OVRInput.SetControllerVibration(0.5f, 0.4f, Controller);
        Invoke(nameof(StopHaptics), 0.15f);
        Disarm();
    }

    private void Disarm()
    {
        IsArmed = false;
        if (_aimed != null) _aimed.SetHighlighted(false);
        _aimed = null;
        if (_armedGlow != null) _armedGlow.SetActive(false);
    }

    private void StopHaptics() => OVRInput.SetControllerVibration(0f, 0f, Controller);

    private void Play(AudioClip clip)
    {
        if (_audio != null && clip != null) _audio.PlayOneShot(clip);
    }

    [ContextMenu("Test: levitate nearest")]
    private void TestLevitateNearest()
    {
        if (!Application.isPlaying || _head == null) return;
        Levitatable best = null;
        float bestDist = float.MaxValue;
        foreach (var l in FindObjectsByType<Levitatable>())
        {
            float d = Vector3.Distance(l.transform.position, _head.position);
            if (!l.IsFloating && d < bestDist) { best = l; bestDist = d; }
        }
        if (best != null) best.FloatTo(_head);
    }
}
