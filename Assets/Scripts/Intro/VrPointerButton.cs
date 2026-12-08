using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A simple world-space button for VR menus: point a controller at it (a laser is drawn) and pull
/// the trigger / press A, or touch it with a hand. Grows and pulses while hovered.
/// Works without the Interaction SDK, so it's usable while the world is hidden.
/// </summary>
public class VrPointerButton : MonoBehaviour
{
    [SerializeField] private Collider _collider;
    [SerializeField] private Transform _leftHand;
    [SerializeField] private Transform _rightHand;
    [SerializeField] private LineRenderer _leftLaser;
    [SerializeField] private LineRenderer _rightLaser;
    [SerializeField] private Transform _visual;
    [SerializeField] private Renderer _frame;
    [SerializeField] private Color _frameIdle = new Color(0.35f, 0.15f, 0.6f, 0.55f);
    [SerializeField] private Color _frameHover = new Color(0.9f, 0.6f, 1f, 0.85f);

    public UnityEvent OnPressed;

    private Vector3 _baseScale = Vector3.one;
    private bool _hovered;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        if (_visual != null) _baseScale = _visual.localScale;
    }

    private void OnDisable()
    {
        if (_leftLaser != null) _leftLaser.enabled = false;
        if (_rightLaser != null) _rightLaser.enabled = false;
        if (_hovered) StopBuzz();
        _hovered = false;
    }

    private void Update()
    {
        bool leftHit = Laser(_leftHand, _leftLaser);
        bool rightHit = Laser(_rightHand, _rightLaser);
        bool poke = Touching(_leftHand) || Touching(_rightHand);
        bool hover = leftHit || rightHit || poke;

        if (hover != _hovered)
        {
            _hovered = hover;
            if (hover) OVRInput.SetControllerVibration(0.5f, 0.2f, rightHit ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch);
            else StopBuzz();
        }
        if (_visual != null)
            _visual.localScale = Vector3.Lerp(_visual.localScale, _baseScale * (hover ? 1.12f : 1f), Time.deltaTime * 10f);
        if (_frame != null)
            _frame.material.SetColor(BaseColorId, Color.Lerp(_frameIdle, _frameHover, hover ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 0f));

        bool pressed = poke
            || (rightHit && (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch) || OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RTouch) || OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RHand)))
            || (leftHit && (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch) || OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.LHand)));
        if (pressed) Press();
    }

    [ContextMenu("Test: Press")]
    public void Press()
    {
        StopBuzz();
        OnPressed?.Invoke();
    }

    private static void StopBuzz()
    {
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
    }

    private bool Laser(Transform hand, LineRenderer line)
    {
        bool valid = _collider != null && hand != null && hand.gameObject.activeInHierarchy && hand.position != Vector3.zero;
        if (!valid)
        {
            if (line != null) line.enabled = false;
            return false;
        }
        var ray = new Ray(hand.position, hand.forward);
        bool hit = _collider.Raycast(ray, out RaycastHit info, 10f);
        if (line != null)
        {
            line.enabled = true;
            line.SetPosition(0, hand.position);
            line.SetPosition(1, hit ? info.point : hand.position + hand.forward * 3f);
            var c = hit ? new Color(1f, 0.85f, 0.4f, 0.9f) : new Color(0.7f, 0.6f, 1f, 0.35f);
            line.startColor = c;
            line.endColor = new Color(c.r, c.g, c.b, 0f);
        }
        return hit;
    }

    private bool Touching(Transform hand)
    {
        if (_collider == null || hand == null || hand.position == Vector3.zero) return false;
        return _collider.bounds.Contains(hand.position);
    }
}
