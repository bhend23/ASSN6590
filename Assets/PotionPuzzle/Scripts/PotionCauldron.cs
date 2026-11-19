using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Potion puzzle: the player drops Ingredients into the cauldron in the order given by the
/// recipe clues hidden around the room. A correct ingredient tints the potion; a wrong one
/// is rejected (wrong sound + buzz) but the player keeps their progress.
/// Adding the full recipe in order fires OnSolved.
///
/// Put this on the object that has the cauldron's TRIGGER collider (e.g. a child "Mouth"
/// with a Box/Sphere Collider, Is Trigger checked, sitting just inside the rim).
/// Same pattern as WordLock / ChessPuzzle: IsSolved + OnSolved for the game manager.
/// </summary>
public class PotionCauldron : MonoBehaviour
{
    [Header("Recipe (in order)")]
    [SerializeField] private string[] _recipe = { "Moonleaf", "Dragon Scale", "Phoenix Feather" };

    [Header("Potion liquid")]
    [Tooltip("Renderer of the liquid surface inside the cauldron.")]
    [SerializeField] private Renderer _liquid;
    [Tooltip("Color property on the liquid's shader. URP Lit uses _BaseColor; change it if you use a custom shader.")]
    [SerializeField] private string _colorProperty = "_BaseColor";
    [SerializeField] private Color _emptyColor = new Color(0.25f, 0.2f, 0.35f);
    [SerializeField] private Color _finishedColor = new Color(1f, 0.8f, 0.2f);
    [SerializeField] private float _colorBlendSeconds = 0.6f;

    [Header("Particles (optional)")]
    [Tooltip("Plays every time something is dropped in.")]
    [SerializeField] private ParticleSystem _splashParticles;
    [Tooltip("Plays once when the potion is finished.")]
    [SerializeField] private ParticleSystem _solvedParticles;

    [Header("Feedback (optional)")]
    [Tooltip("Shows progress like  Ingredients: 1 / 3")]
    [SerializeField] private TMP_Text _progressText;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _addClip;
    [SerializeField] private AudioClip _wrongClip;
    [SerializeField] private AudioClip _solvedClip;
    [SerializeField, Range(0f, 1f)] private float _addHaptic = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _wrongHaptic = 1f;

    public UnityEvent OnSolved;

    public bool IsSolved { get; private set; }

    private int _step;
    private Material _liquidMaterial;
    private int _colorId;
    private Coroutine _blend;

    private void Awake()
    {
        _colorId = Shader.PropertyToID(_colorProperty);
        if (_liquid != null)
        {
            _liquidMaterial = _liquid.material; // per-cauldron copy, so the asset isn't changed
            _liquidMaterial.SetColor(_colorId, _emptyColor);
        }
        UpdateProgressText();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsSolved) return;

        var ingredient = other.GetComponentInParent<Ingredient>();
        if (ingredient == null || ingredient.InCauldron) return;

        if (_splashParticles != null) _splashParticles.Play();
        Debug.Log($"[Potion] Cauldron got '{ingredient.IngredientName}', expected '{_recipe[_step]}'.");

        if (Matches(ingredient.IngredientName, _recipe[_step]))
        {
            _step++;
            BlendTo(_step == _recipe.Length ? _finishedColor : ingredient.LiquidColor);
            Play(_addClip);
            Pulse(_addHaptic);
            if (_step == _recipe.Length) Solve();
        }
        else
        {
            // Wrong ingredient: rejected, but progress is kept.
            Play(_wrongClip);
            Pulse(_wrongHaptic);
        }

        UpdateProgressText();
        StartCoroutine(ingredient.ConsumeAndRespawn());
    }

    private void Solve()
    {
        IsSolved = true;
        if (_solvedParticles != null) _solvedParticles.Play();
        Play(_solvedClip);
        OnSolved?.Invoke();
    }

    private static bool Matches(string a, string b)
    {
        return string.Equals(a.Trim(), b.Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    private void BlendTo(Color target)
    {
        if (_liquidMaterial == null) return;
        if (_blend != null) StopCoroutine(_blend);
        _blend = StartCoroutine(BlendRoutine(target));
    }

    private IEnumerator BlendRoutine(Color target)
    {
        Color start = _liquidMaterial.GetColor(_colorId);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, _colorBlendSeconds);
            _liquidMaterial.SetColor(_colorId, Color.Lerp(start, target, t));
            yield return null;
        }
        _blend = null;
    }

    private void UpdateProgressText()
    {
        if (_progressText == null) return;
        _progressText.text = IsSolved ? "The potion is complete!" : $"Ingredients: {_step} / {_recipe.Length}";
    }

    private void Play(AudioClip clip)
    {
        if (_audioSource != null && clip != null) _audioSource.PlayOneShot(clip);
    }

    private void Pulse(float strength)
    {
        if (strength > 0f) StartCoroutine(PulseRoutine(strength));
    }

    private IEnumerator PulseRoutine(float strength)
    {
        OVRInput.SetControllerVibration(1f, strength, OVRInput.Controller.LTouch);
        OVRInput.SetControllerVibration(1f, strength, OVRInput.Controller.RTouch);
        yield return new WaitForSeconds(0.12f);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
    }

    private void OnDestroy()
    {
        if (_liquidMaterial != null) Destroy(_liquidMaterial);
    }
}
