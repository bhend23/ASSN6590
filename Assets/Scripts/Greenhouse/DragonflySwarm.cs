using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A swarm of dragonflies circling whatever they guard (put this object at the centre, on the floor).
///
/// Every child with a Dragonfly component flies its own loop around this object: its own radius,
/// height, speed and direction, with a gentle bob. Each one buzzes with a fully 3D looping sound,
/// and the controllers vibrate lightly, more strongly the closer a hand gets to a dragonfly.
///
/// Halt() (wired to the swarm's Freezable.OnFrozen) stops every dragonfly exactly where it is,
/// wings still, and silences the buzzing and vibration.
/// </summary>
public class DragonflySwarm : MonoBehaviour
{
    [Header("Flight")]
    [Tooltip("Smallest and largest loop radius, in metres.")]
    [SerializeField] private Vector2 _radius = new Vector2(1.0f, 1.3f);
    [Tooltip("Stretches the loop sideways (X) and front-to-back (Y) so it can wrap around two things in a row.")]
    [SerializeField] private Vector2 _stretch = new Vector2(1f, 1.7f);
    [Tooltip("Lowest and highest flying height above this object, in metres.")]
    [SerializeField] private Vector2 _height = new Vector2(0.9f, 2.4f);
    [Tooltip("Slowest and fastest speed around the loop, in radians per second.")]
    [SerializeField] private Vector2 _speed = new Vector2(0.7f, 1.3f);
    [SerializeField] private float _bob = 0.08f;
    [Tooltip("Same number = same flight paths every time.")]
    [SerializeField] private int _seed = 7;

    [Header("Buzz")]
    [SerializeField] private AudioClip _buzzClip;
    [Tooltip("Volume of each buzzing dragonfly when the player is right next to it.")]
    [SerializeField, Range(0f, 1f)] private float _buzzVolume = 0.6f;
    [Tooltip("At this distance from the player's head (or closer) a dragonfly buzzes at full volume.")]
    [SerializeField] private float _buzzNear = 1f;
    [Tooltip("Beyond this distance a dragonfly can't be heard.")]
    [SerializeField] private float _buzzFar = 12f;
    [Tooltip("How sharply the buzz swells as the player gets closer. 1 = steady, higher = quiet far away and much louder up close.")]
    [SerializeField] private float _buzzSwell = 2f;
    [Tooltip("How many dragonflies carry a buzz sound (spread through the swarm). Fewer sounds are lighter on the headset.")]
    [SerializeField] private int _buzzingFlies = 10;
    [Tooltip("Player head (CenterEyeAnchor). Uses the main camera if empty.")]
    [SerializeField] private Transform _head;

    [Header("Vibration")]
    [SerializeField] private Transform _leftHand;
    [SerializeField] private Transform _rightHand;
    [Tooltip("Hands closer than this to a dragonfly start to feel it.")]
    [SerializeField] private float _hapticRange = 3f;
    [Tooltip("At this distance or closer the vibration is at its strongest.")]
    [SerializeField] private float _hapticFullRange = 1f;
    [SerializeField, Range(0f, 1f)] private float _hapticMax = 0.25f;
    [Tooltip("Optional: the wand. Its controller is left alone while the player is drawing a rune.")]
    [SerializeField] private WandCaster _wand;

    [Header("Testing")]
    [SerializeField] private SpellSource _freezeSource;
    [SerializeField] private Freezable _freezable;

    public bool IsHalted { get; private set; }

    private class Flyer
    {
        public Dragonfly Fly;
        public Transform T;
        public float Radius, Height, Speed, Angle, BobPhase, BobSpeed, Wobble;
        public AudioSource Audio;
    }

    private readonly List<Flyer> _flyers = new List<Flyer>();
    private readonly float[] _lastAmp = new float[2];

    private void Awake()
    {
        BuildFlyers();
        foreach (var f in _flyers) Place(f, 0f, snapRotation: true);
    }

    private void Start()
    {
        if (_buzzClip == null || _flyers.Count == 0) return;
        int count = Mathf.Clamp(_buzzingFlies, 0, _flyers.Count);
        for (int n = 0; n < count; n++)
        {
            var f = _flyers[n * _flyers.Count / count]; // evenly spread through the swarm
            var a = f.T.gameObject.AddComponent<AudioSource>();
            a.clip = _buzzClip;
            a.loop = true;
            a.playOnAwake = false;
            a.volume = 0f; // set every frame from the distance to the player
            a.pitch = Random.Range(0.9f, 1.15f);
            a.spatialBlend = 1f;
            a.spatialize = true;
            // Loudness is handled here (see UpdateBuzz), so Unity's own distance fade is switched off.
            a.rolloffMode = AudioRolloffMode.Custom;
            a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
            a.minDistance = 1f;
            a.maxDistance = _buzzFar;
            a.dopplerLevel = 0.3f;
            a.Play();
            // Start each buzz at a different point so they don't pulse together (seek after Play: seeking first can fail while the clip loads).
            a.timeSamples = Random.Range(0, Mathf.Max(1, _buzzClip.samples - 1));
            f.Audio = a;
        }
    }

    private void BuildFlyers()
    {
        _flyers.Clear();
        var rng = new System.Random(_seed);
        float R(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)rng.NextDouble());
        var flies = GetComponentsInChildren<Dragonfly>(true);
        for (int i = 0; i < flies.Length; i++)
        {
            _flyers.Add(new Flyer
            {
                Fly = flies[i],
                T = flies[i].transform,
                Radius = R(_radius),
                Height = R(_height),
                Speed = R(_speed) * (i % 3 == 2 ? -1f : 1f), // a few fly the other way round
                Angle = i * Mathf.PI * 2f / Mathf.Max(1, flies.Length) + (float)rng.NextDouble() * 0.5f,
                BobPhase = (float)rng.NextDouble() * 6.28f,
                BobSpeed = 1.2f + (float)rng.NextDouble() * 1.3f,
                Wobble = (float)rng.NextDouble() * 6.28f,
            });
        }
    }

    private void Update()
    {
        if (IsHalted) return;
        foreach (var f in _flyers)
        {
            f.Angle += f.Speed * Time.deltaTime;
            Place(f, Time.time, snapRotation: false);
        }
        UpdateBuzz();
        UpdateHaptics();
    }

    private void UpdateBuzz()
    {
        Transform head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
        if (head == null) return;
        foreach (var f in _flyers)
        {
            if (f.Audio == null) continue;
            float d = Vector3.Distance(head.position, f.T.position);
            float k = Mathf.InverseLerp(_buzzFar, _buzzNear, d);
            f.Audio.volume = _buzzVolume * Mathf.Pow(k, _buzzSwell);
        }
    }

    private void Place(Flyer f, float time, bool snapRotation)
    {
        Vector3 p = PathPoint(f, f.Angle, time);
        Vector3 ahead = PathPoint(f, f.Angle + Mathf.Sign(f.Speed) * 0.05f, time);
        f.T.localPosition = p;
        Vector3 dir = transform.TransformDirection(ahead - p);
        if (dir.sqrMagnitude < 1e-6f) return;
        // Bank slightly into the turn.
        Quaternion look = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, -12f * Mathf.Sign(f.Speed));
        f.T.rotation = snapRotation ? look : Quaternion.Slerp(f.T.rotation, look, 1f - Mathf.Exp(-8f * Time.deltaTime));
    }

    private Vector3 PathPoint(Flyer f, float angle, float time)
    {
        float r = f.Radius * (1f + 0.08f * Mathf.Sin(2f * angle + f.Wobble));
        float y = f.Height + _bob * Mathf.Sin(time * f.BobSpeed + f.BobPhase) + 0.1f * Mathf.Sin(angle * 3f + f.Wobble);
        return new Vector3(Mathf.Cos(angle) * r * _stretch.x, y, Mathf.Sin(angle) * r * _stretch.y);
    }

    private void UpdateHaptics()
    {
        Haptic(0, _leftHand, OVRInput.Controller.LTouch);
        Haptic(1, _rightHand, OVRInput.Controller.RTouch);
    }

    private void Haptic(int index, Transform hand, OVRInput.Controller controller)
    {
        if (hand == null) return;
        // Leave the wand controller alone while it is drawing a rune or holding a fireball.
        if (_wand != null && (_wand.IsDrawing || _wand.IsLoaded) && _wand.Controller == controller) { _lastAmp[index] = 0f; return; }

        float nearest = float.MaxValue;
        foreach (var f in _flyers) nearest = Mathf.Min(nearest, Vector3.Distance(hand.position, f.T.position));
        float k = Mathf.InverseLerp(_hapticRange, _hapticFullRange, nearest);
        float amp = k * k * _hapticMax;

        if (amp > 0.01f) OVRInput.SetControllerVibration(0.6f, amp, controller);
        else if (_lastAmp[index] > 0.01f) OVRInput.SetControllerVibration(0f, 0f, controller);
        _lastAmp[index] = amp;
    }

    /// <summary>Wire to the swarm's Freezable.OnFrozen. Every dragonfly stops where it is.</summary>
    public void Halt()
    {
        if (IsHalted) return;
        IsHalted = true;
        foreach (var f in _flyers)
        {
            if (f.Fly != null) f.Fly.HoldStill();
            if (f.Audio != null) f.Audio.Stop();
        }
        StopHaptics();
        Debug.Log("[Swarm] The dragonflies hang frozen in mid-air.");
    }

    private void StopHaptics()
    {
        if (!Application.isPlaying) return;
        if (_lastAmp[0] > 0f) OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        if (_lastAmp[1] > 0f) OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        _lastAmp[0] = _lastAmp[1] = 0f;
    }

    private void OnDisable() => StopHaptics();

    [ContextMenu("Test: Learn Freeze")]
    private void TestLearnFreeze()
    {
        if (!Application.isPlaying) { Debug.Log("[Swarm] Enter Play mode to test."); return; }
        if (_freezeSource == null) { Debug.Log("[Swarm] No Freeze Source set."); return; }
        _freezeSource.Learn();
    }

    [ContextMenu("Test: Freeze swarm")]
    private void TestFreezeSwarm()
    {
        if (!Application.isPlaying) { Debug.Log("[Swarm] Enter Play mode to test."); return; }
        if (_freezable == null) { Debug.Log("[Swarm] No Freezable set."); return; }
        _freezable.Freeze();
    }

    /// <summary>Editor helper: puts the dragonflies at their starting spots so the swarm can be seen while editing.</summary>
    [ContextMenu("Arrange dragonflies")]
    public void Arrange()
    {
        BuildFlyers();
        foreach (var f in _flyers) Place(f, 0f, snapRotation: true);
    }
}
