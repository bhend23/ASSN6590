using System.Collections;
using UnityEngine;

/// <summary>
/// One grabbable potion ingredient (a bottle, herb, crystal, etc.).
/// Set it up as grabbable the same way as the candle (Interaction SDK grab quick action,
/// which also adds the Rigidbody needed for trigger events), then add this component.
/// When it's dropped into the PotionCauldron it disappears and, after a short delay,
/// reappears where it started, so the player can try again after a mistake.
/// </summary>
public class Ingredient : MonoBehaviour
{
    [Tooltip("Must match a name in the PotionCauldron's recipe (not case-sensitive).")]
    [SerializeField] private string _ingredientName = "Moonleaf";
    [Tooltip("Color the potion turns when this ingredient is added correctly.")]
    [SerializeField] private Color _liquidColor = new Color(0.3f, 0.9f, 0.5f);
    [Tooltip("Seconds before the ingredient reappears at its starting spot.")]
    [SerializeField] private float _respawnDelay = 1.5f;

    public string IngredientName => _ingredientName;
    public Color LiquidColor => _liquidColor;

    /// <summary>True from the moment it's dropped in until it respawns (prevents double-counting).</summary>
    public bool InCauldron { get; private set; }

    private Vector3 _homePosition;
    private Quaternion _homeRotation;
    private Rigidbody _rigidbody;

    private void Awake()
    {
        _homePosition = transform.position;
        _homeRotation = transform.rotation;
        _rigidbody = GetComponent<Rigidbody>();
    }

    /// <summary>
    /// Hides the ingredient, then puts it back on its shelf. The cauldron runs this coroutine,
    /// because a coroutine can't keep running on an object that has been deactivated.
    /// </summary>
    public IEnumerator ConsumeAndRespawn()
    {
        InCauldron = true;
        Debug.Log($"[Potion] {name} went into the cauldron. Respawning in {_respawnDelay}s at {_homePosition}.");
        gameObject.SetActive(false); // also ends the grab if the player is still holding it

        yield return new WaitForSeconds(_respawnDelay);

        if (_rigidbody != null)
        {
            // Put the physics body back too, otherwise it can snap back to where it was hidden.
            _rigidbody.position = _homePosition;
            _rigidbody.rotation = _homeRotation;
        }
        transform.SetPositionAndRotation(_homePosition, _homeRotation);
        if (_rigidbody != null && !_rigidbody.isKinematic)
        {
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
        }
        gameObject.SetActive(true);
        InCauldron = false;
        Debug.Log($"[Potion] {name} respawned at {transform.position} (active: {gameObject.activeInHierarchy}).");
    }
}
