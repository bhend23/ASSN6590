using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Put this on the scroll (a Quad using a material with the Custom/InvisibleInk shader).
/// Every frame it tells the shader where the candle flame is, so the hidden word glows into
/// view around it. Once the flame has been held near the scroll for a couple of seconds,
/// the word fades in for good and OnRevealed fires.
/// </summary>
public class InkScroll : MonoBehaviour
{
    [Tooltip("The flame point of the candle. Leave empty to use the first object with a Flame component.")]
    [SerializeField] private Transform _flame;
    [Tooltip("Leave empty to use the Renderer on this object.")]
    [SerializeField] private Renderer _renderer;

    [Header("Permanent reveal")]
    [Tooltip("How close (meters) the flame must be to count as 'warming' the scroll.")]
    [SerializeField] private float _warmDistance = 0.2f;
    [Tooltip("Seconds of warming before the word stays visible. 0 = never stays.")]
    [SerializeField] private float _secondsToReveal = 2f;
    [Tooltip("Seconds for the word to fade in fully once revealed.")]
    [SerializeField] private float _fadeInSeconds = 1.5f;

    [Header("Feedback (optional)")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _revealClip;

    public UnityEvent OnRevealed;

    public bool IsRevealed { get; private set; }

    private static readonly int RevealPosId = Shader.PropertyToID("_RevealPos");
    private static readonly int PermanentId = Shader.PropertyToID("_Permanent");

    private Material _material;
    private float _warmth;
    private float _permanent;

    private void Awake()
    {
        if (_renderer == null) _renderer = GetComponent<Renderer>();
        _material = _renderer.material; // per-scroll copy, so changes don't touch the asset
        _material.SetFloat(PermanentId, 0f);

        if (_flame == null)
        {
            var flame = FindFirstObjectByType<Flame>();
            if (flame != null) _flame = flame.transform;
        }
    }

    private void Update()
    {
        if (_flame == null) return;

        Vector3 flamePos = _flame.position;
        _material.SetVector(RevealPosId, flamePos);

        if (IsRevealed)
        {
            if (_permanent < 1f)
            {
                _permanent = Mathf.MoveTowards(_permanent, 1f, Time.deltaTime / Mathf.Max(0.01f, _fadeInSeconds));
                _material.SetFloat(PermanentId, _permanent);
            }
            return;
        }

        if (_secondsToReveal <= 0f) return;

        float distance = Vector3.Distance(_renderer.bounds.ClosestPoint(flamePos), flamePos);
        if (distance <= _warmDistance) _warmth += Time.deltaTime;
        else _warmth = Mathf.Max(0f, _warmth - Time.deltaTime * 0.5f);

        if (_warmth >= _secondsToReveal)
        {
            IsRevealed = true;
            if (_audioSource != null && _revealClip != null) _audioSource.PlayOneShot(_revealClip);
            OnRevealed?.Invoke();
        }
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }
}
