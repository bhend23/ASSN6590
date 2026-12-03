using UnityEngine;

/// <summary>
/// Gently bobs and spins an object in place, for floating magic orbs, crystals or books.
/// </summary>
public class FloatBob : MonoBehaviour
{
    [Tooltip("How far up and down it drifts, in metres.")]
    [SerializeField] private float _height = 0.08f;
    [Tooltip("Bobs per second.")]
    [SerializeField] private float _speed = 0.5f;
    [Tooltip("Spin around the vertical axis, degrees per second.")]
    [SerializeField] private float _spin = 20f;

    private Vector3 _start;
    private float _phase;

    private void Awake()
    {
        _start = transform.localPosition;
        _phase = Random.value * Mathf.PI * 2f;
    }

    private void Update()
    {
        float y = Mathf.Sin(Time.time * _speed * Mathf.PI * 2f + _phase) * _height;
        transform.localPosition = _start + Vector3.up * y;
        transform.Rotate(0f, _spin * Time.deltaTime, 0f, Space.World);
    }
}
