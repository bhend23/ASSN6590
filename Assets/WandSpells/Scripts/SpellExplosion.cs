using UnityEngine;

/// <summary>
/// One-shot impact explosion: plays its particle systems, flashes a light that fades out,
/// then removes itself.
/// </summary>
public class SpellExplosion : MonoBehaviour
{
    [SerializeField] private Light _flash;
    [SerializeField] private float _flashSeconds = 0.35f;
    [SerializeField] private float _lifetime = 2.5f;
    [SerializeField] private AudioSource _audio;

    private float _flashIntensity;
    private float _t;

    private void Awake()
    {
        if (_flash != null) _flashIntensity = _flash.intensity;
    }

    private void Start()
    {
        foreach (var ps in GetComponentsInChildren<ParticleSystem>())
            if (ps.transform == transform || ps.transform.parent == transform) ps.Play(true);
        if (_audio != null && _audio.clip != null) _audio.Play();
        Destroy(gameObject, _lifetime);
    }

    private void Update()
    {
        _t += Time.deltaTime;
        if (_flash == null) return;
        float k = Mathf.Clamp01(1f - _t / _flashSeconds);
        _flash.intensity = _flashIntensity * k * k;
        _flash.enabled = k > 0f;
    }
}
