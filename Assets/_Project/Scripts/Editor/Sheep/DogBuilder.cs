using System;
using System.Collections.Generic;
using System.IO;
using SheepDerby.Editor.Characters;
using SheepDerby.View.Sheep;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor.Sheep;

/// <summary>白黒の牧羊犬。羊と同じ骨の並びで作り、同じ動きの計算で走らせる。寸法は羊に合わせ、置くときに縮める。</summary>
public static class DogBuilder
{
    const string Folder = "Dog";
    public const string CatalogPath = AssetUtil.Root + "/" + Folder + "/DogCatalog.asset";

    static readonly Vector3[] Heads =
    [
        new(0, 0.80f, -0.30f), new(0, 0.82f, 0.10f), new(0, 0.94f, 0.42f), new(0, 1.14f, 0.62f), new(0, 1.09f, 0.70f), new(-0.075f, 1.24f, 0.60f), new(0.075f, 1.24f, 0.60f), new(0, 0.90f, -0.56f),
        new(-0.13f, 0.66f, 0.32f), new(0.13f, 0.66f, 0.32f), new(-0.125f, 0.36f, 0.34f), new(0.125f, 0.36f, 0.34f), new(-0.125f, 0.06f, 0.33f), new(0.125f, 0.06f, 0.33f),
        new(-0.13f, 0.70f, -0.36f), new(0.13f, 0.70f, -0.36f), new(-0.135f, 0.38f, -0.46f), new(0.135f, 0.38f, -0.46f), new(-0.135f, 0.06f, -0.44f), new(0.135f, 0.06f, -0.44f),
    ];

    static readonly SheepBone[] Solid = [SheepBone.Hips, SheepBone.Chest, SheepBone.Neck, SheepBone.Tail, SheepBone.FrontUpperL, SheepBone.FrontLowerL, SheepBone.HindUpperL, SheepBone.HindLowerL, SheepBone.FrontHoofL, SheepBone.HindHoofL];

    public static SheepCatalog Build()
    {
        Directory.CreateDirectory($"{AssetUtil.Root}/{Folder}");
        AssetDatabase.Refresh();
        // 毛並みが分かるよう、表面を毛の流れに沿って波立たせる
        var body = Fur(Sdf.Mesh(Body, new(new(0, 0.60f, -0.18f), new(0.66f, 1.20f, 1.80f)), 0.027f, WeightOf), 0.016f);
        var head = Fur(Sdf.Mesh(Skull, new(new(0, 1.18f, 0.74f), new(0.44f, 0.50f, 0.62f)), 0.012f, HeadWeight), 0.004f);
        var jaw = Sdf.Mesh(Jaw, new(new(0, 1.05f, 0.84f), new(0.14f, 0.12f, 0.34f)), 0.010f, static _ => SheepBuilder.Only(SheepBone.Jaw));

        // 胸・足先・しっぽの先・鼻すじが白い
        static float White(Vtx v)
        {
            var p = v.P;
            var ragged = (Mathf.PerlinNoise(p.x * 14 + 5, p.y * 14 + p.z * 9 + 3) - 0.5f) * 0.10f;
            var socks = 0.27f - p.y;
            var chest = p.z > 0.05f ? Mathf.Min(p.z - 0.30f, 1.02f - p.y) : -1;
            var tip = p.z < -0.70f ? -0.90f - p.z : -1;
            return Mathf.Max(socks, Mathf.Max(chest, tip)) + ragged;
        }
        static float Blaze(Vtx v) => Mathf.Max(0.030f + Mathf.Max(0, v.P.z - 0.80f) * 0.5f - Mathf.Abs(v.P.x), Mathf.Min(1.10f - v.P.y, v.P.z - 0.70f)) + (Mathf.PerlinNoise(v.P.y * 30, v.P.z * 30) - 0.5f) * 0.012f;

        var catalog = ScriptableObject.CreateInstance<SheepCatalog>();
        (catalog.boneHeads, catalog.boneParents) = (Heads, SheepBuilder.Parents);
        catalog.body = Save("Body", [.. Surface.Clip(body, static v => -White(v)), .. Surface.Clip(head, static v => -Blaze(v))]);
        catalog.face = Save("Face", [.. Surface.Clip(body, White), .. Surface.Clip(head, Blaze), .. jaw]);
        List<Vtx[]> eyes = [];
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f]) eyes.AddRange(SheepBuilder.Ball(new(side * 0.052f, 1.178f, 0.748f), Vector3.one * 0.0195f, SheepBone.Head, 12, new(side * 0.55f, 0.1f, 0.83f)));
        catalog.eyes = Save("Eyes", eyes);
        catalog.hooves = Save("Nose", SheepBuilder.Ball(new(0, 1.115f, 0.985f), new(0.026f, 0.020f, 0.018f), SheepBone.Head, 10));
        catalog.tongue = Save("Tongue", SheepBuilder.Ball(new(0.012f, 1.052f, 0.930f), new(0.024f, 0.007f, 0.090f), SheepBone.Jaw, 12));
        List<Vtx[]> collar = [];
        SheepBuilder.Ring(collar, new(0, 1.00f, 0.50f), Quaternion.FromToRotation(Vector3.up, new(0, 0.22f, 0.22f)), 0.128f, 0.016f, 0.026f, SheepBuilder.Only(SheepBone.Neck));
        catalog.cloth = Save("Collar", collar);
        var fur = AssetUtil.NormalFromHeight($"{Folder}/Fur_N.png", 256, 3.2f, static (u, v) => AssetUtil.Tile(u, v * 0.25f, 48, 3));
        Material Make(string name, float smooth, Texture2D bump = null) => AssetUtil.Lit($"{Folder}/{name}", Color.white, smooth, 0, null, bump, 0.6f, Color.black);
        (catalog.skin, catalog.dark, catalog.clothMaterial) = (Make("Coat", 0.26f, fur), Make("Nose", 0.72f), Make("Collar", 0.3f));
        catalog.eye = AssetUtil.Lit($"{Folder}/Eye", Color.white, 0.92f, 0, AssetUtil.SaveTexture($"{Folder}/Eye.png", 128, 128, static (u, v) =>
        {
            float x = (u - 0.5f) * 2, y = (v - 0.5f) * 2, r = Mathf.Sqrt(x * x + y * y);
            if (new Vector2(x - 0.2f, y - 0.26f).magnitude < 0.10f) return Color.white;
            return r < 0.34f ? new(0.01f, 0.01f, 0.012f) : r < 0.80f ? Color.Lerp(new(0.50f, 0.27f, 0.09f), new(0.20f, 0.10f, 0.04f), r) : new(0.75f, 0.70f, 0.66f);
        }, clamp: true), null, 0, Color.black);
        catalog = AssetUtil.Save(catalog, $"{Folder}/DogCatalog.asset");
        AssetDatabase.SaveAssets();
        return catalog;

        static Mesh Save(string part, List<Vtx[]> triangles) => AssetUtil.Save(Surface.ToMesh(part, [triangles], Heads), $"{Folder}/{part}.asset");
    }

    static List<Vtx[]> Fur(List<Vtx[]> t, float depth) => Surface.SmoothNormals(Surface.Deform(t, v => v.P + v.N * ((Mathf.PerlinNoise(v.P.x * 26 + v.P.y * 20 + 7, v.P.z * 9 + v.P.y * 6 + 5) - 0.45f) * depth * (v.P.y > 0.45f ? 1.6f : 0.4f))));

    static float PartOf(SheepBone bone, Vector3 p)
    {
        var m = new Vector3(Mathf.Abs(p.x), p.y, p.z);
        return bone switch
        {
            SheepBone.Hips => Sdf.Ellipsoid(p, new(0, 0.80f, -0.28f), new(0.150f, 0.165f, 0.27f)),
            SheepBone.Chest => Sdf.Join(Sdf.Ellipsoid(p, new(0, 0.78f, 0.14f), new(0.170f, 0.215f, 0.34f)), Sdf.Ellipsoid(p, new(0, 0.74f, 0.38f), new(0.125f, 0.165f, 0.12f)), 0.10f),
            SheepBone.Neck => Sdf.Capsule(p, new(0, 0.86f, 0.36f), new(0, 1.12f, 0.60f), 0.150f, 0.092f),
            SheepBone.Tail => Sdf.Join(Sdf.Capsule(p, new(0, 0.88f, -0.54f), new(0, 0.66f, -0.80f), 0.045f, 0.080f), Sdf.Capsule(p, new(0, 0.66f, -0.80f), new(0, 0.72f, -1.00f), 0.080f, 0.020f), 0.05f),
            SheepBone.FrontUpperL => Sdf.Capsule(m, new(0.105f, 0.70f, 0.30f), new(0.125f, 0.37f, 0.34f), 0.085f, 0.046f),
            SheepBone.FrontLowerL => Sdf.Capsule(m, new(0.125f, 0.36f, 0.34f), new(0.125f, 0.07f, 0.33f), 0.042f, 0.034f),
            SheepBone.HindUpperL => Sdf.Capsule(m, new(0.095f, 0.72f, -0.34f), new(0.135f, 0.39f, -0.455f), 0.125f, 0.046f),
            SheepBone.HindLowerL => Sdf.Capsule(m, new(0.135f, 0.38f, -0.46f), new(0.135f, 0.07f, -0.44f), 0.042f, 0.034f),
            SheepBone.FrontHoofL => Sdf.Ellipsoid(m, new(0.125f, 0.034f, 0.355f), new(0.046f, 0.036f, 0.064f)),
            SheepBone.HindHoofL => Sdf.Ellipsoid(m, new(0.135f, 0.034f, -0.415f), new(0.046f, 0.036f, 0.064f)),
            _ => 1,
        };
    }

    static float Body(Vector3 p)
    {
        var d = 1f;
        foreach (var bone in Solid) d = Sdf.Join(d, PartOf(bone, p), bone is SheepBone.Neck or SheepBone.Chest ? 0.12f : 0.05f);
        return d;
    }

    static BoneWeight WeightOf(Vector3 p)
    {
        Dictionary<int, float> pairs = [];
        foreach (var bone in Solid)
        {
            var w = Mathf.Exp(-Mathf.Max(PartOf(bone, p), 0) / 0.022f);
            if (w >= 0.02f) pairs[(int)bone + (bone >= SheepBone.FrontUpperL && p.x > 0 ? 1 : 0)] = w;
        }
        if (pairs.Count == 0) pairs[(int)SheepBone.Chest] = 1;
        return Vtx.FromPairs(pairs);
    }

    /// <summary>立って、先だけ前へ折れた耳。</summary>
    static float Ear(Vector3 p)
    {
        var m = new Vector3(Mathf.Abs(p.x), p.y, p.z);
        return Mathf.Max(Sdf.Join(Sdf.Capsule(m, new(0.070f, 1.225f, 0.610f), new(0.098f, 1.320f, 0.600f), 0.040f, 0.024f), Sdf.Capsule(m, new(0.098f, 1.320f, 0.600f), new(0.108f, 1.310f, 0.655f), 0.024f, 0.008f), 0.02f), -Sdf.Ellipsoid(m, new(0.088f, 1.27f, 0.650f), new(0.020f, 0.045f, 0.024f)));
    }

    static float Skull(Vector3 p)
    {
        var m = new Vector3(Mathf.Abs(p.x), p.y, p.z);
        var d = Sdf.Ellipsoid(p, new(0, 1.165f, 0.660f), new(0.092f, 0.092f, 0.115f));
        d = Sdf.Join(d, Sdf.Capsule(p, new(0, 1.120f, 0.780f), new(0, 1.100f, 0.950f), 0.050f, 0.034f), 0.045f);
        d = Sdf.Join(d, Sdf.Ellipsoid(m, new(0.060f, 1.125f, 0.660f), new(0.050f, 0.060f, 0.070f)), 0.04f);
        d = p.z > 0.78f ? Sdf.Cut(d, 1.082f - p.y, 0.010f) : d;
        return Sdf.Join(d, Ear(p), 0.022f);
    }

    static float Jaw(Vector3 p) => Sdf.Cut(Sdf.Capsule(p, new(0, 1.075f, 0.720f), new(0, 1.055f, 0.935f), 0.036f, 0.024f), p.y - 1.070f, 0.010f);

    static BoneWeight HeadWeight(Vector3 p)
    {
        var ear = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.235f, 1.275f, p.y));
        return Vtx.FromPairs(new() { [(int)SheepBone.Head] = 1 - ear, [(int)(p.x < 0 ? SheepBone.EarL : SheepBone.EarR)] = ear });
    }
}
