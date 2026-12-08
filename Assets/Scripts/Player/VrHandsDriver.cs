using System;
using UnityEngine;

/// <summary>
/// Drives the "Free Pack - VR Hands (Rigged)" model (one skinned mesh containing both hands) from
/// the Touch controllers: each hand follows its controller, and the fingers curl with the grip,
/// trigger and thumb buttons. The stock controller models are hidden. When a controller isn't
/// tracked (e.g. you put the controllers down and use hand tracking) that hand is hidden and the
/// Interaction SDK's tracked hands take over.
/// </summary>
public class VrHandsDriver : MonoBehaviour
{
    [Serializable]
    public class Hand
    {
        public OVRInput.Controller Controller = OVRInput.Controller.LTouch;
        [Tooltip("Controller anchor to follow (e.g. TrackingSpace/LeftHandAnchor/LeftControllerAnchor).")]
        public Transform Anchor;
        [Tooltip("Top bone of this hand's chain (J_Left / J_Right).")]
        public Transform Root;
        [Tooltip("Wrist bone (J_Left_Hand / J_Right_Hand).")]
        public Transform Wrist;
        public Transform[] Thumb = new Transform[3];
        public Transform[] Index = new Transform[3];
        public Transform[] Middle = new Transform[3];
        public Transform[] Ring = new Transform[3];
        public Transform[] Pinky = new Transform[3];
        [Tooltip("+1 for the left hand, -1 for the right: which side of the controller the palm faces.")]
        public float PalmSide = 1f;

        [NonSerialized] public Quaternion WristFrame;   // finger/palm frame expressed in wrist space
        [NonSerialized] public Quaternion[][] Bind;
        [NonSerialized] public float Grip, Trigger, Thumbs;
    }

    [SerializeField] private Hand _left = new Hand();
    [SerializeField] private Hand _right = new Hand { Controller = OVRInput.Controller.RTouch, PalmSide = -1f };

    [Header("Placement (in the hand's frame: x = across, y = palm normal, z = along the fingers)")]
    [SerializeField] private Vector3 _wristOffset = new Vector3(0f, -0.035f, -0.085f);
    [Tooltip("Extra shift in the controller's own space (x right, y up, z forward), e.g. down onto the handle.")]
    [SerializeField] private Vector3 _anchorOffset = new Vector3(0f, -0.035f, -0.03f);
    [Tooltip("How far the fingers tilt down from the controller's forward direction.")]
    [SerializeField] private float _pitch = 30f;
    [Tooltip("Roll of the palm around the finger direction.")]
    [SerializeField] private float _roll = -25f;

    [Header("Finger curl (degrees for knuckle, middle, tip joints at full curl)")]
    [SerializeField] private Vector3 _fingerCurl = new Vector3(70f, 95f, 60f);
    [SerializeField] private Vector3 _thumbCurl = new Vector3(15f, 30f, 35f);
    [SerializeField] private float _restCurl = 0.6f;
    [SerializeField] private float _indexRestCurl = 0.2f;
    [SerializeField] private float _curlSpeed = 18f;

    [Header("Hide these renderers (the stock controller models)")]
    [SerializeField] private GameObject[] _hideRenderersUnder;

    private Renderer[] _hidden = Array.Empty<Renderer>();

    private void Awake()
    {
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.updateWhenOffscreen = true;
        // The pack's idle animation would fight the finger poses.
        var animator = GetComponent<Animator>();
        if (animator != null) animator.enabled = false;
        Prepare(_left);
        Prepare(_right);

        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var go in _hideRenderersUnder)
            if (go != null) list.AddRange(go.GetComponentsInChildren<Renderer>(true));
        _hidden = list.ToArray();
    }

    /// <summary>Works out each hand's finger direction and palm normal from the rig itself.</summary>
    private static void Prepare(Hand h)
    {
        h.Bind = new[] { BindOf(h.Thumb), BindOf(h.Index), BindOf(h.Middle), BindOf(h.Ring), BindOf(h.Pinky) };
        if (h.Wrist == null || h.Middle[0] == null) return;

        // Finger direction: wrist -> middle knuckle.
        Vector3 finger = (h.Middle[0].position - h.Wrist.position).normalized;
        // Palm normal: the way the middle finger's tip moves when it curls (+X on these bones).
        Transform knuckle = h.Middle[0];
        Quaternion saved = knuckle.localRotation;
        Vector3 tipBefore = TipPoint(h.Middle);
        knuckle.localRotation = saved * Quaternion.Euler(30f, 0f, 0f);
        Vector3 tipAfter = TipPoint(h.Middle);
        knuckle.localRotation = saved;
        Vector3 palm = Vector3.ProjectOnPlane(tipAfter - tipBefore, finger).normalized;

        Quaternion worldFrame = Quaternion.LookRotation(finger, palm);
        h.WristFrame = Quaternion.Inverse(h.Wrist.rotation) * worldFrame;
    }

    private static Vector3 TipPoint(Transform[] chain)
    {
        var last = chain[chain.Length - 1] != null ? chain[chain.Length - 1] : chain[0];
        var prev = chain.Length > 1 && chain[chain.Length - 2] != null ? chain[chain.Length - 2] : last.parent;
        // Extend past the last joint by its own length to approximate the fingertip.
        return last.position + (last.position - prev.position);
    }

    private static Quaternion[] BindOf(Transform[] chain)
    {
        var q = new Quaternion[chain.Length];
        for (int i = 0; i < chain.Length; i++) q[i] = chain[i] != null ? chain[i].localRotation : Quaternion.identity;
        return q;
    }

    private void LateUpdate()
    {
        Drive(_left);
        Drive(_right);
        for (int i = 0; i < _hidden.Length; i++)
            if (_hidden[i] != null && _hidden[i].enabled) _hidden[i].enabled = false;
    }

    private void Drive(Hand h)
    {
        if (h.Root == null || h.Wrist == null || h.Anchor == null) return;

        bool tracked = Application.isEditor && !OVRManager.isHmdPresent
            ? h.Anchor.gameObject.activeInHierarchy
            : OVRInput.IsControllerConnected(h.Controller) && OVRInput.GetControllerPositionTracked(h.Controller);
        h.Root.localScale = tracked ? Vector3.one : Vector3.zero;
        if (!tracked) return;

        // Inputs, smoothed so fingers move naturally.
        float grip = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, h.Controller);
        float trigger = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, h.Controller);
        bool indexTouch = OVRInput.Get(OVRInput.Touch.PrimaryIndexTrigger, h.Controller);
        bool thumbTouch = OVRInput.Get(OVRInput.Touch.One, h.Controller) || OVRInput.Get(OVRInput.Touch.Two, h.Controller)
                          || OVRInput.Get(OVRInput.Touch.PrimaryThumbstick, h.Controller) || OVRInput.Get(OVRInput.Touch.PrimaryThumbRest, h.Controller);
        float k = 1f - Mathf.Exp(-_curlSpeed * Time.deltaTime);
        h.Grip = Mathf.Lerp(h.Grip, Mathf.Max(_restCurl, grip), k);
        h.Trigger = Mathf.Lerp(h.Trigger, indexTouch ? Mathf.Max(0.35f, trigger) : _indexRestCurl, k);
        h.Thumbs = Mathf.Lerp(h.Thumbs, thumbTouch ? 0.9f : 0.2f, k);

        Place(h);
        Curl(h.Index, h.Bind[1], _fingerCurl * h.Trigger);
        Curl(h.Middle, h.Bind[2], _fingerCurl * h.Grip);
        Curl(h.Ring, h.Bind[3], _fingerCurl * h.Grip);
        Curl(h.Pinky, h.Bind[4], _fingerCurl * h.Grip);
        Curl(h.Thumb, h.Bind[0], _thumbCurl * h.Thumbs);
    }

    /// <summary>Puts the wrist where a hand holding this controller would be.</summary>
    public void Place(Hand h)
    {
        Quaternion desired = h.Anchor.rotation * Quaternion.Euler(_pitch, 0f, 0f)
                             * Quaternion.LookRotation(Vector3.forward, new Vector3(h.PalmSide, 0f, 0f))
                             * Quaternion.Euler(0f, 0f, _roll * h.PalmSide);
        Quaternion wristRot = desired * Quaternion.Inverse(h.WristFrame);
        Vector3 wristPos = h.Anchor.position + h.Anchor.rotation * new Vector3(_anchorOffset.x * h.PalmSide, _anchorOffset.y, _anchorOffset.z)
                           + desired * _wristOffset;

        h.Root.rotation = wristRot * Quaternion.Inverse(h.Wrist.localRotation);
        h.Root.position = wristPos - h.Root.rotation * Vector3.Scale(h.Wrist.localPosition, h.Root.lossyScale);
    }

    private static void Curl(Transform[] chain, Quaternion[] bind, Vector3 degrees)
    {
        for (int i = 0; i < chain.Length && i < 3; i++)
            if (chain[i] != null) chain[i].localRotation = bind[i] * Quaternion.Euler(degrees[i], 0f, 0f);
    }

    // Editor helpers so the placement can be checked without a headset.
    public void EditorPreview(float grip, float trigger, float thumbs)
    {
        Prepare(_left);
        Prepare(_right);
        foreach (var h in new[] { _left, _right })
        {
            if (h.Anchor == null) continue;
            h.Root.localScale = Vector3.one;
            Place(h);
            Curl(h.Index, h.Bind[1], _fingerCurl * trigger);
            Curl(h.Middle, h.Bind[2], _fingerCurl * grip);
            Curl(h.Ring, h.Bind[3], _fingerCurl * grip);
            Curl(h.Pinky, h.Bind[4], _fingerCurl * grip);
            Curl(h.Thumb, h.Bind[0], _thumbCurl * thumbs);
        }
    }

    public void EditorRestore()
    {
        foreach (var h in new[] { _left, _right })
        {
            if (h.Bind == null) continue;
            Restore(h.Thumb, h.Bind[0]); Restore(h.Index, h.Bind[1]); Restore(h.Middle, h.Bind[2]);
            Restore(h.Ring, h.Bind[3]); Restore(h.Pinky, h.Bind[4]);
        }
    }

    private static void Restore(Transform[] chain, Quaternion[] bind)
    {
        for (int i = 0; i < chain.Length; i++) if (chain[i] != null) chain[i].localRotation = bind[i];
    }
}
