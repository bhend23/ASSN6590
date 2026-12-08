using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The shapes the wand knows, as one-stroke 2D paths (x right, y up, about 1 unit tall, as the player
/// sees them). Every spell rune is the outline of a letter in the game's rune font (Assets/Fonts/RUNE.TTF),
/// so what the books, chalkboard and fountain show is exactly what the player draws:
///
///   Spell      Gesture  Font key  Shape
///   Lumos      L        L         stem, then a short hook up-left from its foot
///   Ignis      F        F         stem with two parallel slashes down-left
///   Levitate   V        V         stem with a small triangle on its lower left
///   Translate  O        O         ribbon: two legs crossing at the top, closing into a diamond below
///   Freeze     H        H         N-shape: two stems joined by a diagonal (Hagalaz, hail)
///   Water      W        E         a W (the font's own W key is nearly the same glyph as its V,
///                                 so the W-shaped glyph on the E key is used instead)
///   Grow       G        G         an X drawn without lifting
///
/// Each rune lists the stroke orders people naturally use, so it works however the player traces it.
/// Decoys are everyday shapes (circle, zigzag, square...): a stroke that is closer to a decoy than to
/// any rune is ignored, so random waving doesn't cast anything.
///
/// RuneRecognizer builds its templates from these at start-up ("training"), and the editor benchmark
/// (Tools > Wand > Test Rune Recognition) scores it against fresh noisy strokes.
/// </summary>
public static class RuneShapes
{
    public delegate List<Vector2> Shape(System.Random r);

    /// <summary>Spell name and the gesture name of its rune, in the order the player meets them.</summary>
    public static readonly (string spell, string rune, string fontKey)[] SpellRunes =
    {
        ("Lumos", "L", "L"), ("Ignis", "F", "F"), ("Levitate", "V", "V"), ("Translate", "O", "O"),
        ("Freeze", "H", "H"), ("Water", "W", "E"), ("Grow", "G", "G"),
    };

    /// <summary>Shapes the recognizer knows: gesture name and the stroke orders that count as it.</summary>
    public static readonly (string name, Shape[] variants)[] Known =
    {
        ("L", new Shape[] { RuneL, RuneL_Up, LatinL }),
        ("F", new Shape[] { RuneF, RuneF_StemFirst }),
        ("V", new Shape[] { RuneV, RuneV_Open }),
        ("O", new Shape[] { RuneO, RuneO_Mirror }),
        ("H", new Shape[] { RuneH, RuneH_Back }),
        ("W", new Shape[] { RuneW, RuneW_Back }),
        ("G", new Shape[] { RuneG, RuneG_FromRight, RuneG_FromBottom }),
        // Decoys.
        ("Circle", new Shape[] { Circle }),
        ("Line", new Shape[] { Line }),
        ("Zigzag", new Shape[] { Zigzag }),
        ("Square", new Shape[] { Square }),
        ("Triangle", new Shape[] { Triangle }),
        ("Z", new Shape[] { Zed }),
        ("S", new Shape[] { Ess }),
        ("Spiral", new Shape[] { Spiral }),
        ("Scribble", new Shape[] { Scribble }),
        ("U", new Shape[] { You }),
        ("Infinity", new Shape[] { Infinity }),
        ("Heart", new Shape[] { Heart }),
    };

    /// <summary>Shapes only used to test the recognizer: they must NOT come out as a spell rune.</summary>
    public static readonly (string name, Shape make)[] Unseen =
    {
        ("unseen:Star", Star),
        ("unseen:Check", Check),
        ("unseen:N_Mirrored", NMirrored),
        ("unseen:Arrow", ArrowUp),
        ("unseen:Wave", Wave),
        ("unseen:7", Seven),
        ("unseen:P", Pee),
        ("unseen:Gamma", Gamma),
    };

    public static bool IsSpellRune(string gesture)
    {
        foreach (var s in SpellRunes) if (s.rune == gesture) return true;
        return false;
    }

    /// <summary>The spell a rune casts ("F" -> "Ignis"), or null for decoys.</summary>
    public static string SpellOf(string gesture)
    {
        foreach (var s in SpellRunes) if (s.rune == gesture) return s.spell;
        return null;
    }

    /// <summary>The rune of a spell ("Ignis" -> "F"), case-insensitive, or null.</summary>
    public static string RuneOf(string spell)
    {
        foreach (var s in SpellRunes) if (string.Equals(s.spell, spell, System.StringComparison.OrdinalIgnoreCase)) return s.rune;
        return null;
    }

    public static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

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

    // ---- Spell runes (x right, y up, about 1 unit tall; shapes follow the RUNE.TTF glyphs) ----

    private static Vector2 V2(float x, float y) => new Vector2(x, y);

    private static Vector2[] Reverse(Vector2[] c)
    {
        var o = (Vector2[])c.Clone();
        System.Array.Reverse(o);
        return o;
    }

    // Lumos, font L: stem on the right, short hook rising up-left from its foot.
    private static Vector2[] RuneLCorners(System.Random r)
    {
        float hookX = Rand(r, -0.3f, -0.15f), hookY = Rand(r, -0.25f, -0.05f);
        return new[] { V2(0.15f, 0.5f), V2(0.15f, -0.5f), V2(hookX, hookY) };
    }
    private static List<Vector2> RuneL(System.Random r) => Hand(r, RuneLCorners(r), 50);
    private static List<Vector2> RuneL_Up(System.Random r) => Hand(r, Reverse(RuneLCorners(r)), 50);
    private static List<Vector2> LatinL(System.Random r) =>
        Hand(r, new[] { V2(-0.3f, 0.5f), V2(-0.3f, -0.5f), V2(Rand(r, 0.2f, 0.4f), -0.5f) }, 40);

    // Ignis, font F: stem on the right, two parallel slashes running down-left from it.
    private static Vector2[] RuneFCorners(System.Random r, bool stemFirst)
    {
        float x = 0.2f, j1 = Rand(r, -0.05f, 0.15f), j2 = Rand(r, -0.3f, -0.15f);
        float len1 = Rand(r, 0.5f, 0.65f), len2 = Rand(r, 0.25f, 0.4f);
        Vector2 end1 = V2(x - len1, j1 - len1 * 0.85f), end2 = V2(x - len2, j2 - len2 * 0.85f);
        return stemFirst
            ? new[] { V2(x, 0.5f), V2(x, -0.5f), V2(x, j1), end1, V2(x, j1), V2(x, j2), end2 }
            : new[] { V2(x, 0.5f), V2(x, j1), end1, V2(x, j1), V2(x, j2), end2 };
    }
    private static List<Vector2> RuneF(System.Random r) => Hand(r, RuneFCorners(r, false), 80);
    private static List<Vector2> RuneF_StemFirst(System.Random r) => Hand(r, RuneFCorners(r, true), 80);
    // Levitate, font V: stem on the right with a small triangle hanging off its lower left.
    private static List<Vector2> RuneV(System.Random r)
    {
        float tip = Rand(r, -0.35f, -0.2f), tipY = Rand(r, -0.3f, -0.15f), top = Rand(r, 0f, 0.15f);
        return Hand(r, new[] { V2(0.15f, 0.5f), V2(0.15f, -0.5f), V2(tip, tipY), V2(0.15f, top) }, 60);
    }
    // Same rune, drawn down to the triangle, round its point and down to the foot.
    private static List<Vector2> RuneV_Open(System.Random r)
    {
        float tip = Rand(r, -0.35f, -0.2f), tipY = Rand(r, -0.3f, -0.15f), top = Rand(r, 0f, 0.15f);
        return Hand(r, new[] { V2(0.15f, 0.5f), V2(0.15f, top), V2(tip, tipY), V2(0.15f, -0.5f) }, 60);
    }
    // Translate, font O: two legs crossing at the top, closing into a diamond below (drawn like a
    // ribbon: down one leg, round the diamond, up the other leg).
    private static Vector2[] RuneOCorners(System.Random r)
    {
        float w = Rand(r, 0.25f, 0.35f), cross = Rand(r, 0.05f, 0.2f), leg = Rand(r, 0.25f, 0.4f);
        float side = cross - w;
        return new[]
        {
            V2(-leg, 0.5f), V2(0f, cross), V2(w, side), V2(0f, -0.5f), V2(-w, side), V2(0f, cross), V2(leg, 0.5f),
        };
    }
    private static List<Vector2> RuneO(System.Random r) => Hand(r, RuneOCorners(r), 80);
    private static List<Vector2> RuneO_Mirror(System.Random r)
    {
        var c = RuneOCorners(r);
        for (int i = 0; i < c.Length; i++) c[i].x = -c[i].x;
        return Hand(r, c, 80);
    }

    // Freeze, font H: up the left stem, diagonal down to the right, up the right stem (an N).
    private static Vector2[] RuneHCorners(System.Random r)
    {
        float w = Rand(r, 0.25f, 0.35f);
        return new[] { V2(-w, -0.5f), V2(-w, 0.5f), V2(w, Rand(r, -0.5f, -0.3f)), V2(w, 0.5f) };
    }
    private static List<Vector2> RuneH(System.Random r) => Hand(r, RuneHCorners(r), 60);
    // Started from the top right instead: down, diagonal up-left, down.
    private static List<Vector2> RuneH_Back(System.Random r) => Hand(r, Reverse(RuneHCorners(r)), 60);

    // Water, font E glyph (a W): down the left stem, up to the middle peak, down, up the right stem.
    private static Vector2[] RuneWCorners(System.Random r)
    {
        float w = Rand(r, 0.25f, 0.35f), peak = Rand(r, -0.2f, 0.05f);
        return new[] { V2(-w, 0.5f), V2(-w, -0.5f), V2(0f, peak), V2(w, -0.5f), V2(w, 0.5f) };
    }
    private static List<Vector2> RuneW(System.Random r) => Hand(r, RuneWCorners(r), 70);
    private static List<Vector2> RuneW_Back(System.Random r) => Hand(r, Reverse(RuneWCorners(r)), 70);

    // Grow, font G: an X drawn in one go (one slash, jump across the top or bottom, other slash).
    private static Vector2[] RuneGCorners(System.Random r)
    {
        float w = Rand(r, 0.25f, 0.35f);
        return new[] { V2(-w, 0.5f), V2(w, -0.5f), V2(w, 0.5f), V2(-w, -0.5f) };
    }
    private static List<Vector2> RuneG(System.Random r) => Hand(r, RuneGCorners(r), 60);
    private static List<Vector2> RuneG_FromRight(System.Random r)
    {
        var c = RuneGCorners(r);
        for (int i = 0; i < c.Length; i++) c[i].x = -c[i].x;
        return Hand(r, c, 60);
    }
    // Starting bottom-left: up the slash, down the right side, up the other slash.
    private static List<Vector2> RuneG_FromBottom(System.Random r)
    {
        var c = RuneGCorners(r);
        for (int i = 0; i < c.Length; i++) c[i].y = -c[i].y;
        return Hand(r, c, 60);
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

    private static List<Vector2> NMirrored(System.Random r) =>
        Hand(r, new[] { new Vector2(0.3f, -0.5f), new Vector2(0.3f, 0.5f), new Vector2(-0.3f, -0.5f), new Vector2(-0.3f, 0.5f) }, 60);

    private static List<Vector2> ArrowUp(System.Random r) =>
        Hand(r, new[] { new Vector2(0f, -0.5f), new Vector2(0f, 0.5f), new Vector2(-0.3f, 0.2f), new Vector2(0f, 0.5f), new Vector2(0.3f, 0.2f) }, 60);

    private static List<Vector2> Wave(System.Random r)
    {
        var pts = new List<Vector2>();
        float cycles = Rand(r, 1.5f, 2.5f);
        for (int i = 0; i <= 60; i++) { float t = i / 60f; pts.Add(new Vector2(t - 0.5f, Mathf.Sin(t * cycles * Mathf.PI * 2f) * 0.2f)); }
        return Hand(r, pts.ToArray(), 60, 0.01f);
    }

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

    private static List<Vector2> Infinity(System.Random r)
    {
        var pts = new List<Vector2>();
        for (int i = 0; i <= 70; i++) { float t = i / 70f * Mathf.PI * 2f; pts.Add(new Vector2(Mathf.Sin(t) * 0.5f, Mathf.Sin(t) * Mathf.Cos(t) * 0.5f)); }
        return Hand(r, pts.ToArray(), 70, 0.015f);
    }
}
