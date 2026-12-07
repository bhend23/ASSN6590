using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A loose spellbook page fluttering in the air. When the player touches it, it flies to them,
/// fades away and raises OnCollected (wire it to a SpellSource.Learn).
///
/// The page needs a trigger collider. Only colliders under Player Root (the hands, controllers
/// or body of the player rig) count as a touch.
/// </summary>
public class LoosePage : MonoBehaviour
{
    [SerializeField] private Transform _playerRoot;
    [Tooltip("Player head (CenterEyeAnchor). Uses the main camera if empty.")]
    [SerializeField] private Transform _head;

    [Header("Flutter")]
    [SerializeField] private float _bobHeight = 0.05f;
    [SerializeField] private float _bobSpeed = 1.3f;
    [Tooltip("Slow side-to-side turn, in degrees.")]
    [SerializeField] private float _swayAngle = 12f;
    [Tooltip("Quick paper flutter, in degrees.")]
    [SerializeField] private float _flutterAngle = 6f;
    [SerializeField] private float _flutterSpeed = 7f;

    [Header("Collect")]
    [SerializeField] private float _flySeconds = 1f;
    [Tooltip("Renderers that fade out (their material needs a transparent surface).")]
    [SerializeField] private Renderer[] _fadeRenderers;
    [SerializeField] private TMP_Text[] _fadeTexts;
    [SerializeField] private AudioClip _collectClip;
    [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;

    /// <summary>Raised once the page has flown to the player and faded. Wire to SpellSource.Learn.</summary>
    public UnityEvent OnCollected;

    public bool IsCollected { get; private set; }

    private Vector3 _basePos;
    private Quaternion _baseRot;
    private bool _flying;
    private Material[] _materials;
    private Color[] _baseColors;

    private void Start()
    {
        _basePos = transform.position;
        _baseRot = transform.rotation;
        if (_fadeRenderers != null)
        {
            _materials = new Material[_fadeRenderers.Length];
            _baseColors = new Color[_fadeRenderers.Length];
            for (int i = 0; i < _fadeRenderers.Length; i++)
            {
                if (_fadeRenderers[i] == null) continue;
                _materials[i] = _fadeRenderers[i].material; // per-page copy, so fading doesn't touch the asset
                _baseColors[i] = _materials[i].HasProperty("_BaseColor") ? _materials[i].GetColor("_BaseColor") : Color.white;
            }
        }
    }

    private void Update()
    {
        if (_flying || IsCollected) return;
        float t = Time.time;
        transform.position = _basePos + Vector3.up * (Mathf.Sin(t * _bobSpeed) * _bobHeight);
        transform.rotation = _baseRot * Quaternion.Euler(
            Mathf.Sin(t * _flutterSpeed) * _flutterAngle,
            Mathf.Sin(t * 0.6f) * _swayAngle,
            Mathf.Sin(t * _flutterSpeed * 0.7f + 1f) * _flutterAngle * 0.6f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_flying || IsCollected || !IsPlayer(other)) return;
        Collect();
    }

    [ContextMenu("Test: Touch page")]
    public void Collect()
    {
        if (_flying || IsCollected) return;
        if (!Application.isPlaying) { Debug.Log("[Page] Enter Play mode to test."); return; }
        _flying = true;
        Debug.Log($"[Page] {name} flies to the player.");
        if (_collectClip != null) AudioSource.PlayClipAtPoint(_collectClip, transform.position, _volume);
        StartCoroutine(FlyToPlayer());
    }

    private IEnumerator FlyToPlayer()
    {
        Transform head = Head();
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Vector3 startScale = transform.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.1f, _flySeconds))
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            Vector3 target = head != null ? head.position + head.forward * 0.3f - Vector3.up * 0.05f : startPos;
            transform.position = Vector3.Lerp(startPos, target, k);
            if (head != null)
                transform.rotation = Quaternion.Slerp(startRot, Quaternion.LookRotation(transform.position - head.position, Vector3.up), k);
            transform.localScale = startScale * Mathf.Lerp(1f, 0.6f, k);
            SetAlpha(1f - Mathf.SmoothStep(0.35f, 1f, t));
            yield return null;
        }
        SetAlpha(0f);
        IsCollected = true;
        _flying = false;
        gameObject.SetActive(false);
        Debug.Log($"[Page] {name} collected.");
        OnCollected?.Invoke();
    }

    private void SetAlpha(float a)
    {
        if (_materials != null)
            for (int i = 0; i < _materials.Length; i++)
            {
                if (_materials[i] == null) continue;
                Color c = _baseColors[i];
                c.a *= a;
                if (_materials[i].HasProperty("_BaseColor")) _materials[i].SetColor("_BaseColor", c);
            }
        if (_fadeTexts != null)
            foreach (var t in _fadeTexts) if (t != null) t.alpha = a;
    }

    private bool IsPlayer(Collider other)
    {
        Transform root = _playerRoot != null ? _playerRoot : (Head() != null ? Head().root : null);
        return root != null && other.transform.IsChildOf(root);
    }

    private Transform Head()
    {
        if (_head != null) return _head;
        return Camera.main != null ? Camera.main.transform : null;
    }
}
