using UnityEngine;

/// <summary>
/// Gently pulses the "spell loaded" glow at the wand tip (core size + light intensity).
/// </summary>
public class TipGlowPulse : MonoBehaviour
{
    [SerializeField] private Transform _core;
    [SerializeField] private Light _light;
    [SerializeField] private float _speed = 6f;
    [SerializeField, Range(0f, 1f)] private float _amount = 0.25f;

    private Vector3 _coreScale;
    private float _lightIntensity;

    private void Awake()
    {
        if (_core != null) _coreScale = _core.localScale;
        if (_light != null) _lightIntensity = _light.intensity;
    }

    private void Update()
    {
        float k = 1f + Mathf.Sin(Time.time * _speed) * _amount;
        if (_core != null) _core.localScale = _coreScale * k;
        if (_light != null) _light.intensity = _lightIntensity * k;
    }
}
