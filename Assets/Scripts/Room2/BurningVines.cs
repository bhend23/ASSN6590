using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Vines that a fire spell can burn away (the thorns over the spell room's door).
///
/// They start fireproof. MakeBurnable() (wired to IgnisFireplace.OnLit) arms them, so the player
/// practises Ignis on the fireplace first. Burn() (wired to this object's FireReactor.OnHitByFire)
/// starts the fire, shrinks each vine piece away from the bottom up, switches off this object's
/// colliders and raises OnBurned (wire it to HingedDoor.Open).
///
/// Every direct child of this object counts as a vine piece, except the fire effect itself.
/// </summary>
public class BurningVines : MonoBehaviour
{
    [Tooltip("Fire particles. Kept inactive until the vines burn.")]
    [SerializeField] private GameObject _fire;
    [Tooltip("Optional warm light that flares while the vines burn.")]
    [SerializeField] private Light _fireLight;
    [Tooltip("Seconds of fire before the vines start to shrink.")]
    [SerializeField] private float _catchSeconds = 0.8f;
    [Tooltip("Seconds from the first piece shrinking to the last one starting.")]
    [SerializeField] private float _spreadSeconds = 1.5f;
    [Tooltip("Seconds one piece takes to shrink away.")]
    [SerializeField] private float _shrinkSeconds = 0.8f;
    [Tooltip("Seconds the flames keep going after the last piece is gone.")]
    [SerializeField] private float _fireTailSeconds = 1f;

    public UnityEvent OnBurned;

    public bool IsBurnable { get; private set; }
    public bool IsBurning { get; private set; }
    public bool IsBurned { get; private set; }

    private readonly List<Transform> _pieces = new List<Transform>();
    private readonly List<Vector3> _scales = new List<Vector3>();
    private float _fireLightIntensity;

    private void Awake()
    {
        foreach (Transform c in transform)
        {
            if (_fire != null && c == _fire.transform) continue;
            if (_fireLight != null && c == _fireLight.transform) continue;
            _pieces.Add(c);
        }
        _pieces.Sort((a, b) => a.position.y.CompareTo(b.position.y));
        foreach (var p in _pieces) _scales.Add(p.localScale);
        if (_fireLight != null) _fireLightIntensity = _fireLight.intensity;
    }

    private void Start()
    {
        if (_fire != null) _fire.SetActive(false);
        if (_fireLight != null) { _fireLight.intensity = 0f; _fireLight.enabled = false; }
    }

    /// <summary>Wire to IgnisFireplace.OnLit.</summary>
    public void MakeBurnable()
    {
        IsBurnable = true;
        Debug.Log("[Vines] Can be burned now.");
    }

    /// <summary>Wire to this object's FireReactor.OnHitByFire.</summary>
    public void Burn()
    {
        if (IsBurning || IsBurned) return;
        if (!IsBurnable)
        {
            Debug.Log("[Vines] Hit by fire, but the fireplace isn't lit yet - ignored.");
            return;
        }
        IsBurning = true;
        StartCoroutine(BurnRoutine());
    }

    private IEnumerator BurnRoutine()
    {
        Debug.Log("[Vines] Burning.");
        if (_fire != null) _fire.SetActive(true);
        if (_fireLight != null) _fireLight.enabled = true;

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _catchSeconds))
        {
            if (_fireLight != null) _fireLight.intensity = _fireLightIntensity * t;
            yield return null;
        }

        for (int i = 0; i < _pieces.Count; i++)
        {
            float delay = _pieces.Count > 1 ? _spreadSeconds * i / (_pieces.Count - 1) : 0f;
            StartCoroutine(Shrink(i, delay));
        }
        yield return new WaitForSeconds(_spreadSeconds + _shrinkSeconds);

        foreach (var col in GetComponents<Collider>()) col.enabled = false;
        IsBurning = false;
        IsBurned = true;
        Debug.Log("[Vines] Burned away.");
        OnBurned?.Invoke();

        if (_fire != null)
            foreach (var ps in _fire.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _fireTailSeconds))
        {
            if (_fireLight != null) _fireLight.intensity = _fireLightIntensity * (1f - t);
            yield return null;
        }
        if (_fireLight != null) _fireLight.enabled = false;
        yield return new WaitForSeconds(2f); // let the last particles die out
        if (_fire != null) _fire.SetActive(false);
    }

    private IEnumerator Shrink(int i, float delay)
    {
        yield return new WaitForSeconds(delay);
        Transform p = _pieces[i];
        Vector3 s = _scales[i];
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _shrinkSeconds))
        {
            // Curl up a little before collapsing.
            float k = (1f - t * t) * (1f + Mathf.Sin(t * Mathf.PI) * 0.15f);
            p.localScale = s * k;
            yield return null;
        }
        p.gameObject.SetActive(false);
    }
}
