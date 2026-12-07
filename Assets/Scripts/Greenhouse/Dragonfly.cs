using UnityEngine;

/// <summary>
/// One dragonfly. It only flaps its wings; DragonflySwarm moves it around.
///
/// To swap in a real model: make a prefab with this component on the root, the body facing +Z,
/// and each wing on its own pivot object at the wing root, listed in Wings (right wings first
/// in each pair is not required: the side is worked out from the pivot's position).
/// </summary>
public class Dragonfly : MonoBehaviour
{
    [Tooltip("Wing pivots. Each one swings up and down around the body's forward axis.")]
    [SerializeField] private Transform[] _wings;
    [Tooltip("Wing beats per second.")]
    [SerializeField] private float _flapsPerSecond = 9f;
    [Tooltip("How far each wing swings up and down, in degrees.")]
    [SerializeField] private float _flapAngle = 32f;
    [Tooltip("Front and back wings beat slightly out of step, like a real dragonfly.")]
    [SerializeField] private float _hindWingDelay = 0.25f;

    public bool IsStill { get; private set; }

    private Quaternion[] _rest;
    private float[] _side;  // +1 right, -1 left
    private float[] _delay;
    private float _phase;

    private void Awake()
    {
        int n = _wings != null ? _wings.Length : 0;
        _rest = new Quaternion[n];
        _side = new float[n];
        _delay = new float[n];
        float front = float.MinValue;
        for (int i = 0; i < n; i++)
            if (_wings[i] != null) front = Mathf.Max(front, _wings[i].localPosition.z);
        for (int i = 0; i < n; i++)
        {
            if (_wings[i] == null) continue;
            _rest[i] = _wings[i].localRotation;
            _side[i] = _wings[i].localPosition.x >= 0f ? 1f : -1f;
            _delay[i] = _wings[i].localPosition.z < front - 0.001f ? _hindWingDelay : 0f;
        }
        _phase = Random.value * Mathf.PI * 2f;
    }

    private void Update()
    {
        if (IsStill || _wings == null) return;
        float t = Time.time * _flapsPerSecond * Mathf.PI * 2f + _phase;
        for (int i = 0; i < _wings.Length; i++)
        {
            if (_wings[i] == null) continue;
            float a = Mathf.Sin(t - _delay[i] * Mathf.PI * 2f) * _flapAngle * _side[i];
            _wings[i].localRotation = _rest[i] * Quaternion.Euler(0f, 0f, a);
        }
    }

    /// <summary>Stops the wings exactly where they are.</summary>
    public void HoldStill() => IsStill = true;
}
