using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Scores the wand's RuneRecognizer against fresh strokes it was not built from: other random seed,
/// more noise, random size / facing / tilt / position in front of the head, plus everyday shapes it
/// has never seen (which must not cast anything).
///
/// Tools > Wand > Test Rune Recognition prints, per shape: how often it is recognised correctly,
/// how often it would load a WRONG spell, and what it was taken for.
/// </summary>
public static class RuneRecognizerBench
{
    [MenuItem("Tools/Wand/Test Rune Recognition")]
    public static void RunMenu() => Debug.Log(Run());

    public static string Run(int perShape = 60, int seed = 1234, RuneRecognizer.Settings settings = null)
    {
        var rec = new RuneRecognizer(settings);
        var rng = new System.Random(seed);
        var sb = new StringBuilder();
        sb.AppendLine($"[Wand] Rune recognition test: {rec.TemplateCount} templates, {perShape} strokes per shape.");
        sb.AppendLine("drawn              right  wrong-spell  answers");

        int runeTotal = 0, runeRight = 0, runeWrong = 0, otherTotal = 0, otherSpell = 0;
        var all = new List<(string name, RuneShapes.Shape[] variants)>(RuneShapes.Known);
        foreach (var (n, m) in RuneShapes.Unseen) all.Add((n, new[] { m }));

        foreach (var (name, variants) in all)
        {
            bool isRune = RuneShapes.IsSpellRune(name);
            var counts = new Dictionary<string, int>();
            int right = 0, wrong = 0;
            for (int i = 0; i < perShape; i++)
            {
                var shape = variants[i % variants.Length](rng);
                var world = Place(shape, rng, RuneShapes.Rand(rng, 0.004f, 0.015f), out Vector3 head, out Quaternion headRot);
                var r = rec.Recognize(world, head, headRot);
                string got = r.Accepted ? r.Gesture : "(rejected)";
                counts[got] = counts.TryGetValue(got, out int c) ? c + 1 : 1;
                if (got == name) right++;
                else if (RuneShapes.IsSpellRune(got)) wrong++;
            }
            if (isRune) { runeTotal += perShape; runeRight += right; runeWrong += wrong; }
            else { otherTotal += perShape; otherSpell += wrong; }

            var top = new List<KeyValuePair<string, int>>(counts);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            var answers = new StringBuilder();
            for (int i = 0; i < top.Count && i < 4; i++) answers.Append(i > 0 ? ", " : "").Append(top[i].Key).Append(' ').Append(top[i].Value);
            sb.AppendLine($"{name,-18} {(isRune ? $"{100f * right / perShape,4:0}%" : "    -"),6}  {100f * wrong / perShape,9:0}%  {answers}");
        }
        sb.AppendLine($"Runes: {100f * runeRight / runeTotal:0.0}% right, {100f * runeWrong / runeTotal:0.0}% wrong spell. " +
                      $"Other shapes: {100f * otherSpell / otherTotal:0.0}% would load a spell.");
        return sb.ToString();
    }

    /// <summary>Places one 2D shape in 3D like a player would draw it: random facing, size, tilt and position.</summary>
    public static List<Vector3> Place(List<Vector2> shape, System.Random rng, float noise, out Vector3 headPos, out Quaternion headRot)
    {
        headPos = new Vector3(0f, 1.6f, 0f);
        // Any facing, and the head may be pitched (looking at a target) while drawing.
        headRot = Quaternion.Euler(RuneShapes.Rand(rng, -30f, 30f), (float)(rng.NextDouble() * 360.0), RuneShapes.Rand(rng, -8f, 8f));
        Quaternion yaw = Quaternion.Euler(0f, headRot.eulerAngles.y, 0f);
        float scale = Mathf.Lerp(0.15f, 0.7f, (float)rng.NextDouble());
        Quaternion tilt = Quaternion.Euler(RuneShapes.Rand(rng, -25f, 25f), RuneShapes.Rand(rng, -25f, 25f), RuneShapes.Rand(rng, -12f, 12f));
        Vector3 center = new Vector3(RuneShapes.Rand(rng, -0.35f, 0.45f), RuneShapes.Rand(rng, -0.6f, 0.1f), RuneShapes.Rand(rng, 0.25f, 0.8f));
        // Sloppy starts and ends: the tip often drifts a little before/after the actual rune.
        shape = new List<Vector2>(shape);
        for (int end = 0; end < 2; end++)
        {
            if (rng.NextDouble() > 0.5) continue;
            Vector2 at = end == 0 ? shape[0] : shape[shape.Count - 1];
            float ang = RuneShapes.Rand(rng, 0f, Mathf.PI * 2f), len = RuneShapes.Rand(rng, 0.03f, 0.12f);
            Vector2 tail = at + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len;
            if (end == 0) { shape.Insert(0, tail); shape.Insert(1, Vector2.Lerp(tail, at, 0.5f)); }
            else { shape.Add(Vector2.Lerp(at, tail, 0.5f)); shape.Add(tail); }
        }
        var pts = new List<Vector3>(shape.Count);
        foreach (Vector2 p2 in shape)
        {
            Vector3 local = tilt * new Vector3(p2.x * scale, p2.y * scale, 0f) + center;
            local += new Vector3(RuneShapes.Rand(rng, -1f, 1f), RuneShapes.Rand(rng, -1f, 1f), RuneShapes.Rand(rng, -1f, 1f)) * noise;
            pts.Add(headPos + yaw * local);
        }
        return pts;
    }
}
