using UnityEngine;

/// <summary>
/// Test spell projectile: a glowing red ball that flies straight and pops on impact.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Fireball : MonoBehaviour
{
    [SerializeField] private float _lifetime = 5f;

    private Rigidbody _rb;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.useGravity = false;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    /// <param name="velocity">World-space velocity.</param>
    /// <param name="ignore">Root whose colliders the ball should pass through (the player rig).</param>
    public void Launch(Vector3 velocity, Transform ignore)
    {
        if (ignore != null)
        {
            var mine = GetComponent<Collider>();
            foreach (var c in ignore.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(mine, c);
        }
        _rb.linearVelocity = velocity;
        Destroy(gameObject, _lifetime);
    }

    private void OnCollisionEnter(Collision collision)
    {
        Debug.Log($"[Wand] Fireball hit {collision.collider.name}.");
        Destroy(gameObject);
    }
}
