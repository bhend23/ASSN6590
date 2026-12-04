using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Makes a cauldron start empty. The Water spell fills it, and only then can ingredients
/// go in (the PotionCauldron's trigger collider is switched off until the water is in).
///
/// Put this on the cauldron (the parent object). Set:
///  - Water Surface: the liquid object inside the cauldron (the same one PotionCauldron tints).
///  - Brew Trigger: the trigger collider that has the PotionCauldron on it ("Mouth").
/// The cauldron also needs a normal (non-trigger) collider so the wand can aim at it.
/// </summary>
public class CauldronWater : MonoBehaviour
{
    [SerializeField] private Transform _waterSurface;
    [SerializeField] private Collider _brewTrigger;
    [SerializeField] private float _fillSeconds = 2.5f;
    [Tooltip("Optional: a water stream/splash particle effect played while filling.")]
    [SerializeField] private ParticleSystem _pourEffect;
    [SerializeField] private AudioSource _pourAudio;

    public UnityEvent OnFilled;

    public bool IsFilled { get; private set; }
    private bool _filling;
    private Vector3 _fullScale;

    private void Awake()
    {
        if (_waterSurface != null)
        {
            _fullScale = _waterSurface.localScale;
            _waterSurface.gameObject.SetActive(false);
        }
        if (_brewTrigger != null) _brewTrigger.enabled = false;
    }

    [ContextMenu("Fill")]
    public void Fill()
    {
        if (IsFilled || _filling || !Application.isPlaying) return;
        StartCoroutine(FillRoutine());
    }

    private IEnumerator FillRoutine()
    {
        _filling = true;
        if (_pourEffect != null) _pourEffect.Play();
        if (_pourAudio != null) _pourAudio.Play();

        if (_waterSurface != null)
        {
            _waterSurface.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _fillSeconds))
            {
                // Grow the liquid from flat to full, so it looks like it's rising.
                _waterSurface.localScale = Vector3.Lerp(new Vector3(_fullScale.x * 0.6f, 0.01f, _fullScale.z * 0.6f), _fullScale, t);
                yield return null;
            }
            _waterSurface.localScale = _fullScale;
        }

        if (_pourEffect != null) _pourEffect.Stop();
        if (_brewTrigger != null) _brewTrigger.enabled = true;
        IsFilled = true;
        _filling = false;
        Debug.Log($"[Water] {name} is full - ingredients can go in now.");
        OnFilled?.Invoke();
    }
}
