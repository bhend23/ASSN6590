using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Something the Freeze spell can be cast on.
///
/// Freeze() (call it from the Freeze spell) raises OnFrozen once, which does the actual work
/// (wire it in the Inspector, e.g. to DragonflySwarm.Halt and to switch off a barrier). It only
/// works after the spell in Required Spell has been learned; before that it is ignored with a
/// log message.
/// </summary>
public class Freezable : MonoBehaviour
{
    [Tooltip("The SpellSource that teaches Freeze. Freeze() is ignored until it has been learned.")]
    [SerializeField] private SpellSource _requiredSpell;
    [Tooltip("Soft sound played where this object is when it freezes.")]
    [SerializeField] private AudioClip _frozenClip;
    [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;

    public UnityEvent OnFrozen;

    public bool IsFrozen { get; private set; }

    [ContextMenu("Test: Freeze")]
    public void Freeze()
    {
        if (IsFrozen)
        {
            Debug.Log($"[Freeze] {name} is already frozen - ignored.");
            return;
        }
        if (_requiredSpell != null && !_requiredSpell.IsLearned)
        {
            Debug.Log($"[Freeze] Cast on {name} before {_requiredSpell.SpellName} was learned - ignored.");
            return;
        }
        IsFrozen = true;
        Debug.Log($"[Freeze] {name} is frozen.");
        if (_frozenClip != null && Application.isPlaying)
            AudioSource.PlayClipAtPoint(_frozenClip, transform.position, _volume);
        OnFrozen?.Invoke();
    }
}
