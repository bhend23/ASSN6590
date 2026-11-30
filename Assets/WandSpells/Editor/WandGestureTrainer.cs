using System.Collections.Generic;
using System.IO;
using System.Threading;
using MiVRy;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds StreamingAssets/WandGestures.dat from synthetic strokes so the project has a working
/// gesture set without having to record one by hand. "Circle" is the spell; Line / Zigzag / V
/// are decoys so random scribbles don't get classified as a circle. (No square decoy on purpose:
/// a quickly drawn circle is often boxy and should still count.)
/// Re-record real samples with the MiVRy GestureManager scene any time for better accuracy.
/// </summary>
public static class WandGestureTrainer
{
    private const string OutFile = "WandGestures.dat";
    private const int SamplesPerGesture = 60;

    [MenuItem("Tools/Wand/Train Gesture Database")]
    public static void TrainMenu() => Train();

    public static string Train()
    {
        var gr = new GestureRecognition();
        gr.frameOfReferenceY = GestureRecognition.FrameOfReference.Head;
        gr.frameOfReferenceX = GestureRecognition.FrameOfReference.World;
        gr.frameOfReferenceZ = GestureRecognition.FrameOfReference.World;

        var rng = new System.Random(6590);
        var shapes = new (string name, System.Func<System.Random, List<Vector2>> make)[]
        {
            ("Circle", Circle),
            ("Line", Line),
            ("Zigzag", Zigzag),
            ("V", Vee),
        };

        Vector3 headPos = new Vector3(0f, 1.6f, 0f);
        foreach (var (name, make) in shapes)
        {
            int g = gr.createGesture(name);
            for (int s = 0; s < SamplesPerGesture; s++)
            {
                // Random yaw for the whole sample: the head turns with it, so it's the same relative gesture.
                float yaw = (float)(rng.NextDouble() * 360.0);
                Quaternion headRot = Quaternion.Euler(0f, yaw, 0f);
                float scale = Mathf.Lerp(0.1f, 0.7f, (float)rng.NextDouble());
                // Drawing plane faces the player but can tilt a bit.
                Quaternion tilt = Quaternion.Euler(Rand(rng, -25f, 25f), Rand(rng, -25f, 25f), Rand(rng, -15f, 15f));
                Vector3 center = new Vector3(Rand(rng, -0.35f, 0.45f), Rand(rng, -0.6f, 0.1f), Rand(rng, 0.25f, 0.8f));

                gr.startStroke(headPos, headRot, g);
                foreach (Vector2 p2 in make(rng))
                {
                    Vector3 local = tilt * new Vector3(p2.x * scale, p2.y * scale, 0f) + center;
                    local += new Vector3(Rand(rng, -1f, 1f), Rand(rng, -1f, 1f), Rand(rng, -1f, 1f)) * 0.006f;
                    gr.contdStroke(headPos + headRot * local);
                }
                gr.endStroke();
            }
        }

        gr.setMaxTrainingTime(20);
        gr.startTraining();
        while (gr.isTraining()) Thread.Sleep(100);
        double score = gr.recognitionScore();

        string dir = Application.streamingAssetsPath;
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, OutFile);
        int ret = gr.saveToFile(path);
        AssetDatabase.Refresh();

        string msg = $"[Wand] Trained {gr.numberOfGestures()} gestures, recognition score {score:0.000}, saved to {path} (ret {ret}).";
        Debug.Log(msg);
        return msg;
    }

    private static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

    // ---- Shapes in a unit-ish 2D plane (x right, y up). ----

    private static List<Vector2> Circle(System.Random r)
    {
        float start = Rand(r, 0f, Mathf.PI * 2f);
        float dirSign = r.NextDouble() < 0.5 ? 1f : -1f;
        float sweep = Mathf.PI * 2f * Rand(r, 0.9f, 1.15f);
        float squash = Rand(r, 0.75f, 1.25f);
        // Real strokes are rarely perfectly smooth: half the samples are polygons with 8-24 corners.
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

    private static List<Vector2> Polyline(Vector2[] corners, int n)
    {
        var pts = new List<Vector2>();
        float total = 0f;
        for (int i = 1; i < corners.Length; i++) total += Vector2.Distance(corners[i - 1], corners[i]);
        for (int k = 0; k <= n; k++)
        {
            float d = total * k / n;
            for (int i = 1; i < corners.Length; i++)
            {
                float seg = Vector2.Distance(corners[i - 1], corners[i]);
                if (d <= seg || i == corners.Length - 1)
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

    private static List<Vector2> Line(System.Random r)
    {
        float ang = Rand(r, 0f, 360f);
        return Polyline(new[] { Rot(new Vector2(-0.5f, 0f), ang), Rot(new Vector2(0.5f, 0f), ang) }, 40);
    }

    private static List<Vector2> Zigzag(System.Random r)
    {
        float s = r.NextDouble() < 0.5 ? 1f : -1f;
        return Polyline(new[]
        {
            new Vector2(-0.5f * s, 0.3f), new Vector2(-0.17f * s, -0.3f), new Vector2(0.17f * s, 0.3f), new Vector2(0.5f * s, -0.3f)
        }, 60);
    }

    private static List<Vector2> Vee(System.Random r)
    {
        float s = r.NextDouble() < 0.5 ? 1f : -1f;
        return Polyline(new[] { new Vector2(-0.4f * s, 0.5f), new Vector2(0f, -0.5f), new Vector2(0.4f * s, 0.5f) }, 40);
    }
}
