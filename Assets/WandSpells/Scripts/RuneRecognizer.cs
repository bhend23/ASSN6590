using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Recognises one wand stroke as a rune by comparing it with templates (a "$1 recognizer" style
/// nearest-neighbour match). It replaced MiVRy: MiVRy's free licence stops recognising after 100
/// strokes per app session, which would break the wand halfway through a playthrough, and its
/// trained network kept mixing up the stem runes.
///
/// Training = building the templates: every stroke order of every shape in RuneShapes is sampled
/// a number of times with natural variation (fixed seed, so it is the same every run).
///
/// A stroke is:
///   1. flattened into the player's view (head yaw only, so looking up or down doesn't matter),
///   2. resampled to evenly spaced points, centred, and scaled to unit size (keeping its aspect),
///   3. compared point by point with every template, allowing a small tilt either way.
/// The closest template wins. Its distance becomes the confidence; a stroke that is far from
/// everything, or nearly as close to a different shape, is rejected.
/// </summary>
public class RuneRecognizer
{
    public const int Points = 48;
    private static readonly float[] Tilts = { -16f, -8f, 0f, 8f, 16f };

    public struct Result
    {
        /// <summary>Closest shape ("L", "Circle"...), or "" if the stroke was too short.</summary>
        public string Gesture;
        /// <summary>Mean distance to the closest template (0 = perfect; strokes are unit size).</summary>
        public float Distance;
        /// <summary>Closest different shape and its distance.</summary>
        public string RunnerUp;
        public float RunnerUpDistance;
        /// <summary>0..1, 1 = perfect match. Derived from Distance and the margin over the runner-up.</summary>
        public float Confidence;
        public bool Accepted;
    }

    [System.Serializable]
    public class Settings
    {
        [Tooltip("Strokes further than this from every template are rejected (strokes are scaled to unit size).")]
        public float MaxDistance = 0.16f;
        [Tooltip("The winner must beat the closest different shape by at least this much.")]
        public float MinMargin = 0.012f;
        [Tooltip("Shortest stroke (metres of tip travel) that counts as drawing; shorter ones are trigger twitches.")]
        public float MinPathLength = 0.12f;
    }

    private struct Template
    {
        public string Name;
        public Vector2[] Pts;
    }

    private readonly List<Template> _templates = new List<Template>();
    public Settings Config { get; }
    public int TemplateCount => _templates.Count;

    public RuneRecognizer(Settings settings = null, int samplesPerVariant = 24, int seed = 6590)
    {
        Config = settings ?? new Settings();
        var rng = new System.Random(seed);
        foreach (var (name, variants) in RuneShapes.Known)
            foreach (var make in variants)
                for (int i = 0; i < samplesPerVariant; i++)
                {
                    var pts = Normalize(make(rng));
                    if (pts != null) _templates.Add(new Template { Name = name, Pts = pts });
                }
    }

    /// <summary>World-space tip positions -> 2D as the player sees them (x right, y up), by head yaw.</summary>
    public static List<Vector2> Project(IList<Vector3> world, Vector3 headPos, Quaternion headRot)
    {
        Quaternion inv = Quaternion.Inverse(Quaternion.Euler(0f, headRot.eulerAngles.y, 0f));
        var o = new List<Vector2>(world.Count);
        foreach (var p in world)
        {
            Vector3 l = inv * (p - headPos);
            o.Add(new Vector2(l.x, l.y));
        }
        return o;
    }

    public static float PathLength(IList<Vector2> pts)
    {
        float d = 0f;
        for (int i = 1; i < pts.Count; i++) d += Vector2.Distance(pts[i - 1], pts[i]);
        return d;
    }

    /// <summary>Recognises a stroke given in world space.</summary>
    public Result Recognize(IList<Vector3> world, Vector3 headPos, Quaternion headRot)
    {
        var flat = Project(world, headPos, headRot);
        if (flat.Count < 2 || PathLength(flat) < Config.MinPathLength) return new Result { Gesture = "" };
        return Recognize(flat);
    }

    /// <summary>Recognises a stroke already flattened to 2D (any scale).</summary>
    public Result Recognize(IList<Vector2> flat)
    {
        var pts = Normalize(flat);
        if (pts == null) return new Result { Gesture = "" };

        // Best distance per shape name.
        var best = new Dictionary<string, float>();
        var rotated = new Vector2[Tilts.Length][];
        for (int t = 0; t < Tilts.Length; t++) rotated[t] = Rotate(pts, Tilts[t]);
        foreach (var tpl in _templates)
        {
            float d = float.MaxValue;
            foreach (var r in rotated) d = Mathf.Min(d, MeanDistance(r, tpl.Pts));
            if (!best.TryGetValue(tpl.Name, out float cur) || d < cur) best[tpl.Name] = d;
        }

        var res = new Result { Gesture = "", Distance = float.MaxValue, RunnerUp = "", RunnerUpDistance = float.MaxValue };
        foreach (var kv in best)
        {
            if (kv.Value < res.Distance)
            {
                res.RunnerUp = res.Gesture; res.RunnerUpDistance = res.Distance;
                res.Gesture = kv.Key; res.Distance = kv.Value;
            }
            else if (kv.Value < res.RunnerUpDistance)
            {
                res.RunnerUp = kv.Key; res.RunnerUpDistance = kv.Value;
            }
        }
        float margin = res.RunnerUpDistance - res.Distance;
        res.Accepted = res.Distance <= Config.MaxDistance && margin >= Config.MinMargin;
        float closeness = Mathf.Clamp01(1f - res.Distance / (Config.MaxDistance * 2f));
        float clearness = Mathf.Clamp01(margin / (Config.MinMargin * 4f));
        res.Confidence = res.Accepted ? Mathf.Lerp(0.5f, 1f, closeness * clearness) : closeness * clearness * 0.5f;
        return res;
    }

    // ---- Geometry ----

    /// <summary>Resample to Points evenly spaced points, centre on the centroid, scale the larger side to 1.</summary>
    public static Vector2[] Normalize(IList<Vector2> input)
    {
        if (input == null || input.Count < 2) return null;
        float len = PathLength(input);
        if (len < 1e-5f) return null;

        var o = new Vector2[Points];
        float step = len / (Points - 1), acc = 0f;
        int k = 1;
        o[0] = input[0];
        Vector2 prev = input[0];
        for (int i = 1; i < input.Count && k < Points; i++)
        {
            Vector2 cur = input[i];
            float seg = Vector2.Distance(prev, cur);
            while (seg > 0f && acc + seg >= step && k < Points)
            {
                float t = (step - acc) / seg;
                Vector2 q = Vector2.Lerp(prev, cur, t);
                o[k++] = q;
                seg = Vector2.Distance(q, cur);
                prev = q;
                acc = 0f;
            }
            acc += seg;
            prev = cur;
        }
        while (k < Points) o[k++] = input[input.Count - 1];

        Vector2 c = Vector2.zero, min = o[0], max = o[0];
        foreach (var p in o) { c += p; min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        c /= Points;
        float size = Mathf.Max(max.x - min.x, max.y - min.y);
        if (size < 1e-5f) return null;
        for (int i = 0; i < Points; i++) o[i] = (o[i] - c) / size;
        return o;
    }

    private static Vector2[] Rotate(Vector2[] pts, float deg)
    {
        if (deg == 0f) return pts;
        float a = deg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
        var o = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) o[i] = new Vector2(pts[i].x * cs - pts[i].y * sn, pts[i].x * sn + pts[i].y * cs);
        return o;
    }

    private static float MeanDistance(Vector2[] a, Vector2[] b)
    {
        float d = 0f;
        for (int i = 0; i < a.Length; i++) d += Vector2.Distance(a[i], b[i]);
        return d / a.Length;
    }
}
