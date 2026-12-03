using System;
using System.Collections.Generic;
using System.IO;
using Dynamite3D.RealIvy;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only helper that grows Real Ivy from code (same pipeline as the Real Ivy window:
/// EditorIvyGrowth.Step + EditorMeshBuilder.BuildGeometry) and bakes the result into a plain
/// static mesh, like the window's "Save into scene" button.
/// </summary>
public static class IvyGrower
{
    public const string PresetDir = "Assets/3Dynamite/Real Ivy/DefaultPresets/";

    public static IvyPreset LoadPreset(string name)
    {
        return AssetDatabase.LoadAssetAtPath<IvyPreset>(PresetDir + name + ".asset");
    }

    /// <param name="point">A point on a surface.</param>
    /// <param name="normal">That surface's outward normal.</param>
    /// <param name="steps">Growth iterations; each grows every branch by stepSize.</param>
    /// <param name="meshFolder">Asset folder for the baked mesh, or null to keep it in the scene.</param>
    public static GameObject Grow(IvyPreset preset, Vector3 point, Vector3 normal, int steps, int seed,
        Transform parent, string name, string meshFolder, Action<IvyParameters> tweak = null)
    {
        var p = new IvyParameters();
        p.CopyFrom(preset);
        p.randomSeed = seed;
        p.buffer32Bits = true;
        tweak?.Invoke(p);
        p.UV2IslesSizes = new Dictionary<int, Vector2>();

        var pool = ScriptableObject.CreateInstance<InfoPool>();
        pool.ivyContainer = ScriptableObject.CreateInstance<IvyContainer>();
        pool.ivyContainer.branches = new List<BranchContainer>();
        pool.ivyParameters = p;
        pool.growth = ScriptableObject.CreateInstance<EditorIvyGrowth>();
        pool.growth.infoPool = pool;
        pool.meshBuilder = ScriptableObject.CreateInstance<EditorMeshBuilder>();
        pool.meshBuilder.infoPool = pool;
        pool.meshBuilder.ivyMesh = new Mesh();

        normal = normal.normalized;
        var go = new GameObject(name);
        go.transform.SetParent(parent, true);
        go.transform.position = point + normal * p.minDistanceToSurface;
        go.transform.rotation = Quaternion.LookRotation(normal);
        go.transform.RotateAround(go.transform.position, go.transform.right, 90f);
        pool.ivyContainer.ivyGO = go;
        pool.growth.origin = go.transform.position;

        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { p.branchesMaterial };
        var mf = go.AddComponent<MeshFilter>();

        Physics.SyncTransforms();
        pool.growth.Initialize(go.transform.position, -go.transform.up);
        pool.meshBuilder.InitLeavesData();
        pool.meshBuilder.Initialize();
        pool.growth.growing = true;
        for (int i = 0; i < steps; i++)
            pool.growth.Step();
        pool.growth.growing = false;

        pool.meshBuilder.InitLeavesData();
        pool.meshBuilder.BuildGeometry();
        var mats = mr.sharedMaterials;
        mats[0] = p.branchesMaterial;
        mr.sharedMaterials = mats;

        var mesh = pool.meshBuilder.ivyMesh;
        mesh.name = name;
        mesh.RecalculateBounds();
        if (!string.IsNullOrEmpty(meshFolder))
        {
            EnsureFolder(meshFolder);
            string path = AssetDatabase.GenerateUniqueAssetPath(meshFolder + "/" + name + ".asset");
            AssetDatabase.CreateAsset(mesh, path);
        }
        mf.sharedMesh = mesh;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

        // Growth data is no longer needed once baked.
        foreach (var b in pool.ivyContainer.branches) UnityEngine.Object.DestroyImmediate(b);
        UnityEngine.Object.DestroyImmediate(pool.growth);
        UnityEngine.Object.DestroyImmediate(pool.meshBuilder);
        UnityEngine.Object.DestroyImmediate(pool.ivyContainer);
        UnityEngine.Object.DestroyImmediate(pool);
        return go;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
