using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The hanging ice block with the seed frozen inside. It hangs until Levitate pulls it down
/// (Levitatable on the same object); once the float ends it drops into reach. Melt() (wired to its
/// FireReactor.OnHitByFire) then shrinks and fades the ice away with steam, and swaps the seed frozen
/// in it for a grabbable seed that hovers where it was. Fire is ignored while the ice still hangs.
///
/// Testing: in Play mode right-click this component and pick "Test: Levitate" then "Test: Melt".
/// </summary>
public class MeltingIce : MonoBehaviour
{
    [Tooltip("If set, fire is ignored until the ice has been levitated down.")]
    [SerializeField] private Levitatable _levitatable;
    [Tooltip("The ice's Rigidbody. Kinematic while it hangs; gets gravity once the levitation ends so it drops into reach.")]
    [SerializeField] private Rigidbody _body;
    [Tooltip("Renderer that fades out while melting.")]
    [SerializeField] private Renderer _iceRenderer;
    [Tooltip("Hidden as soon as the ice is levitated (the string it hangs from).")]
    [SerializeField] private GameObject _cord;
    [Tooltip("The ice visual that shrinks away.")]
    [SerializeField] private Transform _ice;
    [Tooltip("The seed frozen in the ice (just a visual).")]
    [SerializeField] private Transform _frozenSeed;
    [Tooltip("The grabbable seed, kept switched off until the ice melts.")]
    [SerializeField] private MagicKey _looseSeed;
    [SerializeField] private Light _glow;
    [SerializeField] private ParticleSystem _steam;
    [SerializeField] private float _meltSeconds = 2.5f;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _meltClip;

    public UnityEvent OnMelted;

    public bool IsLevitated { get; private set; }
    public bool IsMelted { get; private set; }
    private bool _melting;

    private void OnEnable()
    {
        if (_levitatable != null) _levitatable.OnLevitated.AddListener(MarkLevitated);
    }

    private void OnDisable()
    {
        if (_levitatable != null) _levitatable.OnLevitated.RemoveListener(MarkLevitated);
    }

    private bool _dropped;

    private void MarkLevitated()
    {
        IsLevitated = true;
        if (_cord != null) _cord.SetActive(false);
    }

    /// <summary>Same as the Levitate spell pulling the ice down to the player.</summary>
    [ContextMenu("Test: Levitate")]
    private void TestLevitate()
    {
        if (!Application.isPlaying) return;
        if (_levitatable != null && Camera.main != null) _levitatable.FloatTo(Camera.main.transform);
        else MarkLevitated();
    }

    private void Update()
    {
        // Once the levitation has finished, let the ice drop so it rests within reach.
        if (!IsLevitated || _dropped || IsMelted || _body == null) return;
        if (_levitatable != null && _levitatable.IsFloating) return;
        _dropped = true;
        _body.isKinematic = false;
        _body.useGravity = true;
    }

    /// <summary>Wire FireReactor.OnHitByFire to this.</summary>
    [ContextMenu("Test: Melt")]
    public void Melt()
    {
        if (_melting || IsMelted || !Application.isPlaying) return;
        if (_levitatable != null && !IsLevitated)
        {
            Debug.Log("[Ice] Hit by fire while still hanging - levitate it down first.");
            return;
        }
        _melting = true;
        StartCoroutine(MeltRoutine());
    }

    private IEnumerator MeltRoutine()
    {
        if (_audio != null && _meltClip != null) _audio.PlayOneShot(_meltClip);
        if (_steam != null) _steam.Play();
        Vector3 start = _ice != null ? _ice.localScale : Vector3.one;
        float glow = _glow != null ? _glow.intensity : 0f;
        var block = new MaterialPropertyBlock();
        Color baseColor = _iceRenderer != null && _iceRenderer.sharedMaterial != null && _iceRenderer.sharedMaterial.HasProperty("_BaseColor")
            ? _iceRenderer.sharedMaterial.GetColor("_BaseColor") : Color.white;
        bool released = false;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _meltSeconds))
        {
            // Melts faster at the end, and a little more in height than width.
            float e = t * t;
            if (_ice != null) _ice.localScale = Vector3.Scale(start, new Vector3(1f - e * 0.9f, 1f - e, 1f - e * 0.9f));
            if (_glow != null) _glow.intensity = glow * (1f - e);
            if (_iceRenderer != null)
            {
                Color c = baseColor; c.a = baseColor.a * (1f - e);
                _iceRenderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                _iceRenderer.SetPropertyBlock(block);
            }
            if (!released && t > 0.75f) { ReleaseSeed(); released = true; }
            yield return null;
        }
        if (!released) ReleaseSeed();
        if (_ice != null) _ice.gameObject.SetActive(false);
        // Nothing solid is left, so stop the body falling through the floor.
        if (_body != null) { _body.isKinematic = true; _body.useGravity = false; }
        if (_steam != null) _steam.Stop();
        IsMelted = true;
        Debug.Log("[Ice] Melted - the seed is free.");
        OnMelted?.Invoke();
    }

    private void ReleaseSeed()
    {
        if (_looseSeed == null) return;
        Transform seed = _looseSeed.transform;
        if (_frozenSeed != null)
        {
            seed.SetPositionAndRotation(_frozenSeed.position, _frozenSeed.rotation);
            _frozenSeed.gameObject.SetActive(false);
        }
        _looseSeed.Reveal();
    }
}
