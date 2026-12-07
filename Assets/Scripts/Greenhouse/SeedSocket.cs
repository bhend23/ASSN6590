using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A trigger over the pot's soil. When the seed touches it, the seed is taken out of the player's
/// hand, sinks into the soil and GrowingPlant.PlantSeed() is called.
///
/// Testing: in Play mode right-click this component and pick "Test: Plant seed".
/// </summary>
[RequireComponent(typeof(Collider))]
public class SeedSocket : MonoBehaviour
{
    [SerializeField] private Rigidbody _seed;
    [SerializeField] private GrowingPlant _plant;
    [Tooltip("Where the seed sinks to (on the soil surface).")]
    [SerializeField] private Transform _plantPoint;
    [Tooltip("Turned off when the seed goes in, e.g. its grab interaction and MagicKey.")]
    [SerializeField] private Behaviour[] _disableOnPlant;
    [SerializeField] private float _sinkSeconds = 0.8f;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _plantClip;

    public UnityEvent OnPlanted;
    public bool IsPlanted { get; private set; }
    private bool _planting;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (_seed != null && other.attachedRigidbody == _seed) Plant();
    }

    [ContextMenu("Test: Plant seed")]
    public void Plant()
    {
        if (_planting || IsPlanted || !Application.isPlaying) return;
        _planting = true;
        StartCoroutine(PlantRoutine());
    }

    private IEnumerator PlantRoutine()
    {
        if (_seed != null)
        {
            foreach (var b in _disableOnPlant) if (b != null) b.enabled = false;
            _seed.gameObject.SetActive(true);
            // Wait for the Grabbable to finish letting go before taking over.
            yield return null;
            yield return null;
            _seed.isKinematic = true;
            _seed.useGravity = false;
            Transform s = _seed.transform;
            Vector3 from = s.position, scale = s.localScale;
            Vector3 to = _plantPoint != null ? _plantPoint.position : transform.position;
            Quaternion rot = s.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _sinkSeconds))
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                // Drift over the soil, then press down into it.
                s.position = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.05f;
                s.rotation = Quaternion.Slerp(rot, Quaternion.identity, e);
                s.localScale = scale * (t < 0.7f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.7f) / 0.3f));
                yield return null;
            }
            _seed.gameObject.SetActive(false);
        }
        if (_audio != null && _plantClip != null) _audio.PlayOneShot(_plantClip);
        IsPlanted = true;
        Debug.Log("[Seed] Planted.");
        if (_plant != null) _plant.PlantSeed();
        OnPlanted?.Invoke();
    }
}
