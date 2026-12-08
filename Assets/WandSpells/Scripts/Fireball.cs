using UnityEngine;

/// <summary>
/// Fireball projectile: the hun0fx fireball effect riding on a sphere collider. It flies straight,
/// stops on anything solid and spawns a small explosion at the impact point. Whatever it hits is
/// set alight if it (or a parent) has a FireReactor: the fireplace, the vines over the door, the ice.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class Fireball : MonoBehaviour
{
    [SerializeField] private float _lifetime = 5f;
    [Tooltip("Spawned where the fireball hits something.")]
    [SerializeField] private GameObject _explosionPrefab;
    [Tooltip("The fire effect. Detached on impact so its smoke trail fades out instead of vanishing.")]
    [SerializeField] private ParticleSystem _vfx;
    [SerializeField] private float _trailFadeSeconds = 2f;

    private Rigidbody _rb;
    private bool _exploded;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.useGravity = false;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    /// <param name="velocity">World-space velocity.</param>
    /// <param name="ignore">Root whose colliders the fireball should pass through (the player rig).</param>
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
        if (_exploded) return;
        _exploded = true;

        Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        Vector3 normal = collision.contactCount > 0 ? collision.GetContact(0).normal : -_rb.linearVelocity.normalized;
        Debug.Log($"[Wand] Fireball hit {collision.collider.name} at {point}.");
        collision.collider.GetComponentInParent<FireReactor>()?.HitByFire();

        if (_explosionPrefab != null)
            // Nudge it off the surface so the blast isn't half buried in the wall.
            Instantiate(_explosionPrefab, point + normal * 0.1f, Quaternion.LookRotation(normal));

        if (_vfx != null)
        {
            _vfx.transform.SetParent(null, true);
            _vfx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(_vfx.gameObject, _trailFadeSeconds);
        }
        Destroy(gameObject);
    }
}
