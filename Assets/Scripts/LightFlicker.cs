using UnityEngine;

/// <summary>
/// Makes a light flicker like a flame: smooth random wobble in brightness, with an
/// occasional quick dip. Put it on any Light (candle, torch, brazier, cauldron glow).
/// </summary>
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [Tooltip("How far brightness wanders from the starting intensity, as a fraction (0.25 = +/-25%).")]
    [SerializeField, Range(0f, 1f)] private float _amount = 0.25f;
    [Tooltip("How fast the flicker moves. Candles ~3, torches ~5, a slow eerie glow ~1.")]
    [SerializeField] private float _speed = 4f;
    [Tooltip("Chance per second of a short dip, like a gust of air.")]
    [SerializeField] private float _dipsPerSecond = 0.3f;

    private Light _light;
    private float _baseIntensity;
    private float _seed;
    private float _dip;

    private void Awake()
    {
        _light = GetComponent<Light>();
        _baseIntensity = _light.intensity;
        _seed = Random.value * 100f;
    }

    private void Update()
    {
        if (Random.value < _dipsPerSecond * Time.deltaTime) _dip = 0.35f;
        _dip = Mathf.MoveTowards(_dip, 0f, Time.deltaTime * 2f);

        float noise = Mathf.PerlinNoise(_seed, Time.time * _speed) * 2f - 1f;
        _light.intensity = _baseIntensity * (1f + noise * _amount - _dip * _amount * 2f);
    }
}
