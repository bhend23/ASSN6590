using UnityEngine;

/// <summary>
/// Finds what the wand is pointing at, forgivingly: first a fat ray (sphere cast) from the tip,
/// then, if that hit nothing useful, the target of the right kind whose centre is closest to the
/// wand's line within a cone. The cone matters for things without solid colliders, like the
/// dragonfly swarm.
/// </summary>
public static class SpellAim
{
    public static T Find<T>(Transform tip, float maxDistance, float coneDegrees, float rayRadius = 0.2f) where T : Component
    {
        if (tip == null) return null;
        if (Physics.SphereCast(tip.position, rayRadius, tip.forward, out RaycastHit hit, maxDistance, ~0,
                               QueryTriggerInteraction.Ignore))
        {
            var direct = hit.collider.GetComponentInParent<T>();
            if (direct != null && direct.IsUsable()) return direct;
        }

        T best = null;
        float bestAngle = coneDegrees;
        foreach (var c in Object.FindObjectsByType<T>(FindObjectsInactive.Exclude))
        {
            Vector3 to = Center(c) - tip.position;
            float d = to.magnitude;
            if (d > maxDistance || d < 0.01f) continue;
            float a = Vector3.Angle(tip.forward, to);
            if (a < bestAngle) { best = c; bestAngle = a; }
        }
        return best;
    }

    /// <summary>Centre of everything the target renders, or its position if it renders nothing.</summary>
    public static Vector3 Center(Component c)
    {
        var rs = c.GetComponentsInChildren<Renderer>();
        bool any = false;
        Bounds b = default;
        foreach (var r in rs)
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any ? b.center : c.transform.position;
    }

    private static bool IsUsable(this Component c) =>
        !(c is Behaviour b) || b.isActiveAndEnabled;
}
