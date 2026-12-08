using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The thorny vines growing over Room 2's north door. Hit them with a fireball (draw F, say
/// "ignis") and they catch fire, shrivel away, and the door behind them swings open into Room 3.
///
/// Put this on an object with a solid (non-trigger) Box Collider covering the doorway, just in
/// front of the vines: the fireball has no other way of "seeing" the vines, which have no colliders.
/// Set Vines to the parent of the vine/thorn meshes (Room2/Ivy/Door_Trapped).
///
/// Testing without a headset: right-click this component while playing and pick "Burn".
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class VineBarrier : MonoBehaviour
{
    [Header("Vines")]
    [Tooltip("Parent of the vine and thorn meshes covering the door. Every renderer under it burns away.")]
    [SerializeField] private Transform _vines;
    [Tooltip("Seconds the vines take to shrivel away.")]
    [SerializeField] private float _burnSeconds = 2.5f;
    [Tooltip("Fire effect spawned along the vines when they catch (e.g. Hun0FX FX_Fire_01).")]
    [SerializeField] private GameObject _firePrefab;
    [Tooltip("Scale for each fire. Hun0FX effects are huge at 1; the fireball uses 0.15.")]
    [SerializeField] private float _fireScale = 0.18f;
    [Tooltip("How many fires to spread across the doorway.")]
    [SerializeField] private int _fireCount = 6;
    [Tooltip("Optional orange light that flares while the vines burn.")]
    [SerializeField] private Light _fireLight;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _burnClip;

    [Header("Door behind the vines")]
    [Tooltip("The door to swing open once the vines are gone. Its pivot must be on the hinge edge.")]
    [SerializeField] private Transform _door;
    [Tooltip("Degrees around the hinge. Negative swings the door north, into Room 3.")]
    [SerializeField] private float _openAngle = -90f;
    [SerializeField] private float _openSeconds = 2.5f;

    public UnityEvent OnBurned;

    public bool IsBurned { get; private set; }
    private bool _burning;
    private BoxCollider _box;
    private float _fireLightIntensity;

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
        _box.isTrigger = false;
        if (_fireLight != null)
        {
            _fireLightIntensity = _fireLight.intensity;
            _fireLight.enabled = false;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.rigidbody != null && collision.rigidbody.GetComponent<Fireball>() != null) Burn();
    }

    [ContextMenu("Burn")]
    public void Burn()
    {
        if (_burning || IsBurned || !Application.isPlaying) return;
        StartCoroutine(BurnRoutine());
    }

    private IEnumerator BurnRoutine()
    {
        _burning = true;
        Debug.Log("[Vines] Caught fire!");
        if (_audio != null && _burnClip != null) _audio.PlayOneShot(_burnClip);

        // Fires spread across the doorway, slightly staggered so it looks like it catches.
        var fires = new List<GameObject>();
        if (_firePrefab != null)
        {
            Bounds b = _box.bounds;
            var rng = new System.Random();
            for (int i = 0; i < _fireCount; i++)
            {
                Vector3 p = new Vector3(
                    Mathf.Lerp(b.min.x, b.max.x, (float)rng.NextDouble()),
                    Mathf.Lerp(b.min.y, b.max.y * 0.8f, (float)i / Mathf.Max(1, _fireCount - 1)),
                    Mathf.Lerp(b.min.z, b.max.z, (float)rng.NextDouble()));
                var fire = Instantiate(_firePrefab, p, Quaternion.identity);
                fire.transform.localScale = Vector3.one * _fireScale;
                fires.Add(fire);
            }
        }

        // Shrink each vine piece towards its own centre while the fire burns.
        var pieces = new List<(Transform t, Vector3 scale)>();
        if (_vines != null)
            foreach (var r in _vines.GetComponentsInChildren<Renderer>())
                pieces.Add((r.transform, r.transform.localScale));

        if (_fireLight != null) _fireLight.enabled = true;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _burnSeconds))
        {
            // Hold full size briefly (catching), then shrivel.
            float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, t));
            foreach (var (tr, scale) in pieces) if (tr != null) tr.localScale = scale * k;
            if (_fireLight != null)
                _fireLight.intensity = _fireLightIntensity * Mathf.Sin(t * Mathf.PI) * (0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 8f, 0f));
            yield return null;
        }

        if (_vines != null) _vines.gameObject.SetActive(false);
        if (_fireLight != null) _fireLight.enabled = false;
        _box.enabled = false; // let the player (and spells) through
        foreach (var f in fires) if (f != null) Destroy(f, 1.5f);
        IsBurned = true;
        _burning = false;
        Debug.Log("[Vines] Burned away - the door opens.");
        OnBurned?.Invoke();

        if (_door != null)
        {
            Quaternion closed = _door.localRotation;
            Quaternion open = closed * Quaternion.Euler(0f, _openAngle, 0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _openSeconds))
            {
                _door.localRotation = Quaternion.Slerp(closed, open, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            _door.localRotation = open;
        }
    }
}
