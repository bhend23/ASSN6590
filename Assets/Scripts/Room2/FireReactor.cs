using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Put this on anything that reacts to fire spells (the fireplace, the vines over the door).
/// The fireball calls HitByFire() on the object it hits; wire OnHitByFire in the Inspector to
/// whatever should happen (IgnisFireplace.Light, BurningVines.Burn, ...).
///
/// The object needs a (non-trigger) Collider on itself or a child, so the fireball has something
/// to hit. Finding it from a hit: collision.collider.GetComponentInParent&lt;FireReactor&gt;().
///
/// Testing without a headset: press Play, right-click this component and pick "Test: Hit by fire".
/// </summary>
public class FireReactor : MonoBehaviour
{
    public UnityEvent OnHitByFire;

    [ContextMenu("Test: Hit by fire")]
    public void HitByFire()
    {
        Debug.Log($"[Fire] {name} was hit by fire.");
        OnHitByFire?.Invoke();
    }
}
