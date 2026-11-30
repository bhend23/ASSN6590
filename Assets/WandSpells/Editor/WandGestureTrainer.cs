using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using MiVRy;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds StreamingAssets/WandGestures.dat from synthetic strokes so the project has a working
/// gesture set without having to record one by hand.
///
/// Spell rune: "F", drawn as ONE stroke (the wand records one stroke per trigger hold): start
/// top-right, left along the top, down to the middle, out right for the middle bar and back, then
/// down to the bottom.
/// Everything else is a decoy: MiVRy always answers with the closest known gesture, so the more
/// common shapes it knows, the less often a random stroke lands on the spell.
///
/// ExportTestStrokes() writes fresh strokes (other seed, more noise, plus shapes the model never saw)
/// for scoring outside Unity, to check how often each lands on a spell rune.
/// </summary>
public static class WandGestureTrainer
{
    private const string OutFile = "WandGestures.dat";
    // MiVRy's training breaks down past ~1,500 samples in total (score collapses), so keep
    // shapes x samples under that.
    private const int SamplesPerGesture = 100;
    private const int TrainingSeconds = 240;
    private const int MaxAttempts = 3;
    private const double GoodScore = 0.85;
    /// <summary>Gesture names that count as the fireball rune.</summary>
    public static readonly string[] SpellRunes = { "F" };

    private delegate List<Vector2> Shape(System.Random r);

    // Shapes the model is trained on.
    private static readonly (string name, Shape make)[] Trained =
    {
        ("F", F_TopFirst),
        ("Circle", Circle),
        ("Line", Line),
        ("Zigzag", Zigzag),
        ("V", Vee),
        ("Square", Square),
        ("Triangle", Triangle),
        ("Z", Zed),
        ("S", Ess),
        ("L", Ell),
        ("Spiral", Spiral),
        ("Scribble", Scribble),
        // Near-misses of the F, so a stroke has to really be an F:
        ("Gamma", Gamma),   // top bar + stem, no middle bar
        ("E", Eee),         // F with a bottom bar
        ("F_StemFirst", F_StemFirst), // an F drawn bottom-up is a different stroke; not the rune
    };

    // Extra shapes only used for testing (never trained): they must NOT come out as a spell rune.
    private static readonly (string name, Shape make)[] Unseen =
    {
        ("unseen:Star", Star),
        ("unseen:Check", Check),
        ("unseen:U", You),
        ("unseen:N", En),
        ("unseen:W", DoubleU),
        ("unseen:Heart", Heart),
        ("unseen:Infinity", Infinity),
        ("unseen:T", Tee),
        ("unseen:P", Pee),
        ("unseen:7", Seven),
    };

    [MenuItem("Tools/Wand/Train Gesture Database")]
    public static void TrainMenu() => Debug.Log(Train());

    private static GestureRecognition NewRecognizer()
    {
        var gr = new GestureRecognition();
        gr.frameOfReferenceY = GestureRecognition.FrameOfReference.Head;
        gr.frameOfReferenceX = GestureRecognition.FrameOfReference.World;
        gr.frameOfReferenceZ = GestureRecognition.FrameOfReference.World;
        return gr;
    }

    private static string DbPath => Path.Combine(Application.streamingAssetsPath, OutFile);

    /// <summary>
    /// Trains the database. MiVRy's training is quite random (the same data can score anywhere from
    /// ~0.4 to ~0.9), so it retrains up to MaxAttempts times and keeps the best-scoring result.
    /// Takes TrainingSeconds per attempt.
    /// </summary>
    public static string Train()
    {
        double best = -1;
        string log = "";
        for (int attempt = 1; attempt <= MaxAttempts && best < GoodScore; attempt++)
        {
            var gr = NewRecognizer();
            var rng = new System.Random(6590);
            foreach (var (name, make) in Trained)
            {
                int g = gr.createGesture(name);
                for (int s = 0; s < SamplesPerGesture; s++) Feed(gr, make(rng), rng, Rand(rng, 0.003f, 0.014f), g);
            }

            gr.setMaxTrainingTime(TrainingSeconds);
            gr.startTraining();
            while (gr.isTraining()) Thread.Sleep(100);
            double score = gr.recognitionScore();
            log += $" attempt {attempt}: {score:0.000}";
            if (score > best)
            {
                best = score;
                Directory.CreateDirectory(Application.streamingAssetsPath);
                gr.saveToFile(DbPath);
            }
        }
        AssetDatabase.Refresh();
        return $"[Wand] Trained {Trained.Length} gestures,{log}. Kept {best:0.000}, saved to {DbPath}." +
               (best < GoodScore ? " (Below target - consider training again.)" : "");
    }

    /// <summary>Places one 2D shape in 3D: random facing, size, tilt and position in front of the head.</summary>
    private static List<Vector3> Place(List<Vector2> shape, System.Random rng, float noise, out Vector3 headPos, out Quaternion headRot)
    {
        headPos = new Vector3(0f, 1.6f, 0f);
        headRot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
        float scale = Mathf.Lerp(0.15f, 0.7f, (float)rng.NextDouble());
        Quaternion tilt = Quaternion.Euler(Rand(rng, -25f, 25f), Rand(rng, -25f, 25f), Rand(rng, -12f, 12f));
        Vector3 center = new Vector3(Rand(rng, -0.35f, 0.45f), Rand(rng, -0.6f, 0.1f), Rand(rng, 0.25f, 0.8f));
        var pts = new List<Vector3>(shape.Count);
        foreach (Vector2 p2 in shape)
        {
            Vector3 local = tilt * new Vector3(p2.x * scale, p2.y * scale, 0f) + center;
            local += new Vector3(Rand(rng, -1f, 1f), Rand(rng, -1f, 1f), Rand(rng, -1f, 1f)) * noise;
            pts.Add(headPos + headRot * local);
        }
        return pts;
    }

    private static void Feed(GestureRecognition gr, List<Vector2> shape, System.Random rng, float noise, int trainAs)
    {
        var pts = Place(shape, rng, noise, out Vector3 headPos, out Quaternion headRot);
        gr.startStroke(headPos, headRot, trainAs);
        foreach (var p in pts) gr.contdStroke(p);
        gr.endStroke();
    }

    /// <summary>
    /// Writes fresh test strokes (other seed, more noise, plus shapes never trained) to a text file.
    /// Recognising them inside the Editor would use up MiVRy's free 100-recognitions-per-process
    /// allowance and break the wand until Unity restarts, so they are scored outside Unity
    /// (Tools~/eval_gestures.py) instead. Format per line: name|hx,hy,hz|qx,qy,qz,qw|x,y,z;x,y,z;...
    /// </summary>
    public static string ExportTestStrokes(string path, int perShape = 40) =>
        ExportStrokes(path, 1234, perShape, 0.012f, 0.012f, true);

    /// <summary>Same format, for training experiments outside Unity (same seed and noise as Train()).</summary>
    public static string ExportTrainingStrokes(string path, int perShape = 150) =>
        ExportStrokes(path, 6590, perShape, 0.003f, 0.014f, false);

    private static string ExportStrokes(string path, int seed, int perShape, float noiseMin, float noiseMax, bool includeUnseen)
    {
        var rng = new System.Random(seed);
        var all = new List<(string, Shape)>(Trained);
        if (includeUnseen) all.AddRange(Unseen);
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        foreach (var (name, make) in all)
            for (int i = 0; i < perShape; i++)
            {
                var pts = Place(make(rng), rng, Rand(rng, noiseMin, noiseMax), out Vector3 h, out Quaternion q);
                sb.Append(name).Append('|')
                  .Append(string.Format(ci, "{0},{1},{2}|{3},{4},{5},{6}|", h.x, h.y, h.z, q.x, q.y, q.z, q.w));
                for (int k = 0; k < pts.Count; k++)
                    sb.Append(string.Format(ci, k == 0 ? "{0:0.#####},{1:0.#####},{2:0.#####}" : ";{0:0.#####},{1:0.#####},{2:0.#####}", pts[k].x, pts[k].y, pts[k].z));
                sb.Append('\n');
            }
        File.WriteAllText(path, sb.ToString());
        return $"[Wand] Wrote {all.Count * perShape} test strokes to {path}.";
    }

    private static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

    // ---- Helpers ----

    /// <summary>Resamples a corner list into n+1 evenly spaced points.</summary>
    private static List<Vector2> Polyline(IList<Vector2> corners, int n)
    {
        var pts = new List<Vector2>();
        float total = 0f;
        for (int i = 1; i < corners.Count; i++) total += Vector2.Distance(corners[i - 1], corners[i]);
        for (int k = 0; k <= n; k++)
        {
            float d = total * k / n;
            for (int i = 1; i < corners.Count; i++)
            {
                float seg = Vector2.Distance(corners[i - 1], corners[i]);
                if (d <= seg || i == corners.Count - 1)
                {
                    pts.Add(Vector2.Lerp(corners[i - 1], corners[i], seg > 0 ? Mathf.Clamp01(d / seg) : 0f));
                    break;
                }
                d -= seg;
            }
        }
        return pts;
    }

    private static Vector2 Rot(Vector2 v, float deg)
    {
        float a = deg * Mathf.Deg2Rad;
        return new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));
    }

    /// <summary>Hand-drawn feel: jitter every corner, slant (italic) and slight rotation.</summary>
    private static List<Vector2> Hand(System.Random r, Vector2[] corners, int n, float jitter = 0.05f, float slant = 0.15f, float rot = 10f)
    {
        float sl = Rand(r, -slant, slant);
        float ro = Rand(r, -rot, rot);
        var c = new Vector2[corners.Length];
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 p = corners[i] + new Vector2(Rand(r, -jitter, jitter), Rand(r, -jitter, jitter));
            p.x += p.y * sl;
            c[i] = Rot(p, ro);
        }
        return Polyline(c, n);
    }

    // ---- Spell runes (x right, y up, about 1 unit tall) ----

    private static List<Vector2> F_TopFirst(System.Random r)
    {
        float w = Rand(r, 0.45f, 0.7f), mid = Rand(r, -0.08f, 0.12f), bar = w * Rand(r, 0.6f, 0.95f);
        float back = Rand(r, 0.75f, 1f); // how far the pen comes back along the middle bar
        float x0 = -w / 2f;
        var c = new List<Vector2>
        {
            new Vector2(x0 + w, 0.5f), new Vector2(x0, 0.5f), new Vector2(x0, mid),
            new Vector2(x0 + bar, mid), new Vector2(x0 + bar * (1f - back), mid), new Vector2(x0, -0.5f),
        };
        return Hand(r, c.ToArray(), 80);
    }

    private static List<Vector2> F_StemFirst(System.Random r)
    {
        float w = Rand(r, 0.45f, 0.7f), mid = Rand(r, -0.08f, 0.12f), bar = w * Rand(r, 0.6f, 0.95f);
        float back = Rand(r, 0.75f, 1f);
        float x0 = -w / 2f;
        var c = new[]
        {
            new Vector2(x0, -0.5f), new Vector2(x0, mid), new Vector2(x0 + bar, mid),
            new Vector2(x0 + bar * (1f - back), mid), new Vector2(x0, 0.5f), new Vector2(x0 + w, 0.5f),
        };
        return Hand(r, c, 80);
    }

    // ---- Decoys ----

    private static List<Vector2> Circle(System.Random r)
    {
        float start = Rand(r, 0f, Mathf.PI * 2f);
        float dirSign = r.NextDouble() < 0.5 ? 1f : -1f;
        float sweep = Mathf.PI * 2f * Rand(r, 0.85f, 1.15f);
        float squash = Rand(r, 0.7f, 1.3f);
        int corners = r.NextDouble() < 0.5 ? 60 : r.Next(8, 25);
        var c = new Vector2[corners + 1];
        for (int i = 0; i <= corners; i++)
        {
            float a = start + dirSign * sweep * i / corners;
            float wobble = 1f + Rand(r, -0.08f, 0.08f);
            c[i] = new Vector2(Mathf.Cos(a) * squash, Mathf.Sin(a)) * 0.5f * wobble;
        }
        return Polyline(c, 60);
    }

    private static List<Vector2> Line(System.Random r)
    {
        float ang = Rand(r, 0f, 360f);
        return Polyline(new[] { Rot(new Vector2(-0.5f, 0f), ang), Rot(new Vector2(0.5f, 0f), ang) }, 40);
    }

    private static List<Vector2> Zigzag(System.Random r)
    {
        float s = r.NextDouble() < 0.5 ? 1f : -1f;
        return Hand(r, new[]
        {
            new Vector2(-0.5f * s, 0.3f), new Vector2(-0.17f * s, -0.3f), new Vector2(0.17f * s, 0.3f), new Vector2(0.5f * s, -0.3f)
        }, 60);
    }

    private static List<Vector2> Vee(System.Random r)
    {
        float s = r.NextDouble() < 0.5 ? 1f : -1f;
        return Hand(r, new[] { new Vector2(-0.4f * s, 0.5f), new Vector2(0f, -0.5f), new Vector2(0.4f * s, 0.5f) }, 40);
    }

    private static Vector2[] Rotated(Vector2[] ring, int start, bool reverse)
    {
        var o = new Vector2[ring.Length + 1];
        for (int i = 0; i <= ring.Length; i++)
        {
            int k = reverse ? (start - i + ring.Length * 2) % ring.Length : (start + i) % ring.Length;
            o[i] = ring[k];
        }
        return o;
    }

    private static List<Vector2> Square(System.Random r)
    {
        var ring = new[] { new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, -0.5f), new Vector2(-0.5f, -0.5f) };
        return Hand(r, Rotated(ring, r.Next(4), r.NextDouble() < 0.5), 60);
    }

    private static List<Vector2> Triangle(System.Random r)
    {
        var ring = new[] { new Vector2(0f, 0.5f), new Vector2(0.5f, -0.4f), new Vector2(-0.5f, -0.4f) };
        return Hand(r, Rotated(ring, r.Next(3), r.NextDouble() < 0.5), 60);
    }

    private static List<Vector2> Zed(System.Random r) =>
        Hand(r, new[] { new Vector2(-0.4f, 0.5f), new Vector2(0.4f, 0.5f), new Vector2(-0.4f, -0.5f), new Vector2(0.4f, -0.5f) }, 60);

    private static List<Vector2> Ell(System.Random r) =>
        Hand(r, new[] { new Vector2(-0.3f, 0.5f), new Vector2(-0.3f, -0.5f), new Vector2(0.3f, -0.5f) }, 40);

    private static List<Vector2> Ess(System.Random r)
    {
        var pts = new List<Vector2>();
        float squash = Rand(r, 0.7f, 1.2f);
        for (int i = 0; i <= 60; i++)
        {
            float t = i / 60f;
            // Top half curls one way, bottom half the other.
            float a = t < 0.5f ? Mathf.Lerp(0.25f, 1.5f, t * 2f) * Mathf.PI : Mathf.Lerp(0.5f, -0.75f, (t - 0.5f) * 2f) * Mathf.PI;
            Vector2 c = t < 0.5f ? new Vector2(0f, 0.25f) : new Vector2(0f, -0.25f);
            pts.Add(c + new Vector2(Mathf.Cos(a) * 0.3f * squash, Mathf.Sin(a) * 0.25f));
        }
        return Hand(r, pts.ToArray(), 60, 0.02f);
    }

    private static List<Vector2> Spiral(System.Random r)
    {
        var pts = new List<Vector2>();
        float turns = Rand(r, 1.6f, 2.6f), dir = r.NextDouble() < 0.5 ? 1f : -1f, start = Rand(r, 0f, 6.28f);
        for (int i = 0; i <= 80; i++)
        {
            float t = i / 80f, a = start + dir * t * turns * Mathf.PI * 2f;
            pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Lerp(0.05f, 0.5f, t));
        }
        if (r.NextDouble() < 0.5) pts.Reverse();
        return Polyline(pts, 80);
    }

    private static List<Vector2> Scribble(System.Random r)
    {
        int n = r.Next(4, 9);
        var c = new Vector2[n];
        for (int i = 0; i < n; i++) c[i] = new Vector2(Rand(r, -0.5f, 0.5f), Rand(r, -0.5f, 0.5f));
        return Polyline(c, 70);
    }

    // ---- Test-only shapes ----

    private static List<Vector2> Star(System.Random r)
    {
        var c = new Vector2[6];
        for (int i = 0; i <= 5; i++) { float a = Mathf.PI / 2f + i * 4f * Mathf.PI / 5f; c[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f; }
        return Hand(r, c, 70);
    }

    private static List<Vector2> Check(System.Random r) =>
        Hand(r, new[] { new Vector2(-0.4f, 0f), new Vector2(-0.1f, -0.4f), new Vector2(0.5f, 0.5f) }, 40);

    private static List<Vector2> You(System.Random r)
    {
        var pts = new List<Vector2> { new Vector2(-0.35f, 0.5f) };
        for (int i = 0; i <= 20; i++) { float a = Mathf.PI + Mathf.PI * i / 20f; pts.Add(new Vector2(Mathf.Cos(a) * 0.35f, -0.15f + Mathf.Sin(a) * 0.35f)); }
        pts.Add(new Vector2(0.35f, 0.5f));
        return Hand(r, pts.ToArray(), 60, 0.02f);
    }

    private static List<Vector2> En(System.Random r) =>
        Hand(r, new[] { new Vector2(-0.35f, -0.5f), new Vector2(-0.35f, 0.5f), new Vector2(0.35f, -0.5f), new Vector2(0.35f, 0.5f) }, 60);

    private static List<Vector2> DoubleU(System.Random r) =>
        Hand(r, new[] { new Vector2(-0.5f, 0.5f), new Vector2(-0.25f, -0.5f), new Vector2(0f, 0.2f), new Vector2(0.25f, -0.5f), new Vector2(0.5f, 0.5f) }, 60);

    private static List<Vector2> Heart(System.Random r)
    {
        var pts = new List<Vector2>();
        for (int i = 0; i <= 60; i++)
        {
            float t = i / 60f * Mathf.PI * 2f;
            pts.Add(new Vector2(16f * Mathf.Pow(Mathf.Sin(t), 3f), 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t)) / 34f);
        }
        return Hand(r, pts.ToArray(), 60, 0.015f);
    }

    private static List<Vector2> Tee(System.Random r) =>
        Hand(r, new[] { new Vector2(-0.35f, 0.5f), new Vector2(0.35f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, -0.5f) }, 50);

    private static List<Vector2> Seven(System.Random r) =>
        Hand(r, new[] { new Vector2(-0.3f, 0.5f), new Vector2(0.3f, 0.5f), new Vector2(-0.1f, -0.5f) }, 40);

    private static List<Vector2> Pee(System.Random r)
    {
        var pts = new List<Vector2> { new Vector2(-0.25f, -0.5f), new Vector2(-0.25f, 0.5f) };
        for (int i = 0; i <= 16; i++) { float a = Mathf.PI / 2f - Mathf.PI * i / 16f; pts.Add(new Vector2(-0.25f + Mathf.Cos(a) * 0.4f, 0.25f + Mathf.Sin(a) * 0.25f)); }
        return Hand(r, pts.ToArray(), 60, 0.02f);
    }

    // Top bar + stem with no middle bar (an F missing its middle stroke).
    private static List<Vector2> Gamma(System.Random r) =>
        Hand(r, new[] { new Vector2(0.3f, 0.5f), new Vector2(-0.3f, 0.5f), new Vector2(-0.3f, -0.5f) }, 50);

    // F plus a bottom bar.
    private static List<Vector2> Eee(System.Random r) =>
        Hand(r, new[]
        {
            new Vector2(0.3f, 0.5f), new Vector2(-0.3f, 0.5f), new Vector2(-0.3f, 0f), new Vector2(0.2f, 0f),
            new Vector2(-0.3f, 0f), new Vector2(-0.3f, -0.5f), new Vector2(0.3f, -0.5f),
        }, 80);

    private static List<Vector2> Infinity(System.Random r)
    {
        var pts = new List<Vector2>();
        for (int i = 0; i <= 70; i++) { float t = i / 70f * Mathf.PI * 2f; pts.Add(new Vector2(Mathf.Sin(t) * 0.5f, Mathf.Sin(t) * Mathf.Cos(t) * 0.5f)); }
        return Hand(r, pts.ToArray(), 70, 0.015f);
    }
}
