using System;
using System.Collections.Generic;
using System.IO;
using SheepDerby.Editor.Characters;
using SheepDerby.View.Sheep;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor.Sheep;

/// <summary>羊を距離関数から作る。毛は、体の表面を何枚も重ねた層で表す。</summary>
public static class SheepBuilder
{
    const string Folder = "Sheep";
    public const string CatalogPath = AssetUtil.Root + "/" + Folder + "/SheepCatalog.asset";
    /// <summary>毛の層の数。</summary>
    const int Layers = SheepShape.WoolLayers;

    /// <summary>骨の根元。左は x が負。</summary>
    static readonly Vector3[] Heads =
    [
        new(0, 0.80f, -0.30f), new(0, 0.82f, 0.10f), new(0, 0.95f, 0.42f), new(0, 1.26f, 0.66f), new(0, 1.19f, 0.70f), new(-0.075f, 1.31f, 0.66f), new(0.075f, 1.31f, 0.66f), new(0, 0.92f, -0.58f),
        new(-0.15f, 0.66f, 0.32f), new(0.15f, 0.66f, 0.32f), new(-0.145f, 0.36f, 0.34f), new(0.145f, 0.36f, 0.34f), new(-0.145f, 0.075f, 0.33f), new(0.145f, 0.075f, 0.33f),
        new(-0.15f, 0.70f, -0.36f), new(0.15f, 0.70f, -0.36f), new(-0.155f, 0.38f, -0.46f), new(0.155f, 0.38f, -0.46f), new(-0.155f, 0.075f, -0.44f), new(0.155f, 0.075f, -0.44f),
    ];

    internal static readonly int[] Parents = [-1, 0, 1, 2, 3, 3, 3, 0, 1, 1, 8, 9, 10, 11, 0, 0, 14, 15, 16, 17];

    [MenuItem("Tools/おっさん羊ダービー/羊を再生成")]
    public static SheepCatalog Build()
    {
        Directory.CreateDirectory($"{AssetUtil.Root}/{Folder}");
        AssetDatabase.Refresh();
        var body = Sdf.Mesh(Body, new(new(0, 0.62f, -0.04f), new(0.74f, 1.30f, 1.50f)), 0.027f, WeightOf);
        var head = Subtle(Sdf.Mesh(Skull, new(new(0, 1.24f, 0.75f), new(0.58f, 0.40f, 0.50f)), 0.0105f, HeadWeight));
        var jaw = Sdf.Mesh(Jaw, new(new(0, 1.15f, 0.80f), new(0.14f, 0.14f, 0.28f)), 0.009f, _ => Only(SheepBone.Jaw));

        // 毛の生える所は肌色、そうでない脚は顔と同じ色
        static float Woolly(Vtx v) => WoolLength(v.P) - 0.006f;
        List<Vtx[]> skin = Surface.Clip(body, Woolly), legs = Surface.Clip(body, v => -Woolly(v));
        List<Vtx[]> hooves = Surface.Clip(legs, v => 0.062f - v.P.y), shins = Surface.Clip(legs, v => v.P.y - 0.062f);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            hooves.AddRange(Ball(new(side * 0.0185f, 1.192f, 0.934f), new(0.0085f, 0.006f, 0.007f), SheepBone.Head, 8));

        var catalog = ScriptableObject.CreateInstance<SheepCatalog>();
        (catalog.boneHeads, catalog.boneParents) = (Heads, Parents);
        catalog.body = Save("Body", skin);
        catalog.face = Save("Face", [.. shins, .. head, .. jaw]);
        catalog.hooves = Save("Hooves", hooves);
        catalog.eyes = Save("Eyes", Eyes());
        catalog.tongue = Save("Tongue", Ball(new(0, 1.158f, 0.815f), new(0.019f, 0.010f, 0.062f), SheepBone.Jaw, 12));
        catalog.horns = Save("Horns", Horns());
        catalog.bell = Save("Bell", Bell());
        catalog.cloth = AssetUtil.Save(Cloth(body), $"{Folder}/Cloth.asset");
        catalog.wool = AssetUtil.Save(Wool([.. skin, .. Surface.Clip(head, Woolly)]), $"{Folder}/Wool.asset");
        Materials(catalog);
        Debug.Log($"[SD] sheep 肌={catalog.body.vertexCount} 顔と脚={catalog.face.vertexCount} 毛={catalog.wool.vertexCount}");
        catalog = AssetUtil.Save(catalog, $"{Folder}/SheepCatalog.asset");
        AssetDatabase.SaveAssets();
        return catalog;

        static Mesh Save(string part, List<Vtx[]> triangles) => AssetUtil.Save(Surface.ToMesh(part, [triangles], Heads), $"{Folder}/{part}.asset");
    }

    internal static BoneWeight Only(SheepBone bone) => new() { boneIndex0 = (int)bone, weight0 = 1 };
    static Vector3 Mirror(Vector3 p) => new(Mathf.Abs(p.x), p.y, p.z);

    // ---- 形 ----

    /// <summary>骨ごとの形。左右は x の絶対値で兼ねる。</summary>
    static float PartOf(SheepBone bone, Vector3 p)
    {
        var m = Mirror(p);
        return bone switch
        {
            SheepBone.Hips => Sdf.Ellipsoid(p, new(0, 0.80f, -0.28f), new(0.215f, 0.225f, 0.31f)),
            SheepBone.Chest => Sdf.Join(Sdf.Ellipsoid(p, new(0, 0.80f, 0.08f), new(0.225f, 0.245f, 0.37f)), Sdf.Ellipsoid(p, new(0, 0.76f, 0.33f), new(0.16f, 0.18f, 0.15f)), 0.10f),
            SheepBone.Neck => Sdf.Capsule(p, new(0, 0.88f, 0.34f), new(0, 1.235f, 0.625f), 0.155f, 0.078f),
            SheepBone.Tail => Sdf.Capsule(p, new(0, 0.90f, -0.57f), new(0, 0.70f, -0.67f), 0.042f, 0.026f),
            SheepBone.FrontUpperL => Sdf.Capsule(m, new(0.125f, 0.70f, 0.30f), new(0.145f, 0.37f, 0.34f), 0.090f, 0.036f),
            SheepBone.FrontLowerL => Sdf.Join(Sdf.Capsule(m, new(0.145f, 0.36f, 0.34f), new(0.145f, 0.10f, 0.33f), 0.034f, 0.024f), Sdf.Ellipsoid(m, new(0.145f, 0.352f, 0.346f), new(0.040f, 0.046f, 0.042f)), 0.03f),
            SheepBone.HindUpperL => Sdf.Capsule(m, new(0.110f, 0.74f, -0.34f), new(0.155f, 0.39f, -0.455f), 0.145f, 0.040f),
            SheepBone.HindLowerL => Sdf.Join(Sdf.Capsule(m, new(0.155f, 0.38f, -0.46f), new(0.155f, 0.10f, -0.44f), 0.034f, 0.025f), Sdf.Ellipsoid(m, new(0.155f, 0.385f, -0.472f), new(0.034f, 0.050f, 0.040f)), 0.03f),
            SheepBone.FrontHoofL => Hoof(m, new(0.145f, 0, 0.33f)),
            SheepBone.HindHoofL => Hoof(m, new(0.155f, 0, -0.44f)),
            _ => 1,
        };
    }

    static float Hoof(Vector3 p, Vector3 at)
    {
        var d = Sdf.Join(Sdf.Capsule(p, at + new Vector3(0, 0.090f, 0), at + new Vector3(0, 0.052f, 0.012f), 0.030f, 0.034f), Sdf.Capsule(p, at + new Vector3(0, 0.040f, 0.010f), at + new Vector3(0, 0.022f, 0.034f), 0.040f, 0.038f), 0.02f);
        return Sdf.Cut(d, 0.002f - p.y, 0.008f);
    }

    static readonly SheepBone[] Solid = [SheepBone.Hips, SheepBone.Chest, SheepBone.Neck, SheepBone.Tail, SheepBone.FrontUpperL, SheepBone.FrontLowerL, SheepBone.HindUpperL, SheepBone.HindLowerL, SheepBone.FrontHoofL, SheepBone.HindHoofL];

    static float Body(Vector3 p)
    {
        var d = 1f;
        foreach (var bone in Solid) d = Sdf.Join(d, PartOf(bone, p), bone is SheepBone.Neck ? 0.12f : bone is SheepBone.FrontUpperL or SheepBone.HindUpperL or SheepBone.Chest ? 0.07f : 0.022f);
        return d;
    }

    static BoneWeight WeightOf(Vector3 p)
    {
        Dictionary<int, float> pairs = [];
        foreach (var bone in Solid)
        {
            var d = Mathf.Max(PartOf(bone, p), 0);
            var w = Mathf.Exp(-d / 0.020f);
            if (w < 0.02f) continue;
            // 対になる骨は、左右で番号を分ける
            var pair = bone >= SheepBone.FrontUpperL;
            pairs[(int)bone + (pair && p.x > 0 ? 1 : 0)] = w;
        }
        if (pairs.Count == 0) pairs[(int)SheepBone.Chest] = 1;
        return Vtx.FromPairs(pairs);
    }

    static float Ear(Vector3 p)
    {
        var m = Mirror(p);
        var q = Quaternion.Euler(0, 0, 16) * (m - new Vector3(0.150f, 1.300f, 0.650f)); // 少し垂れる
        var leaf = Sdf.Ellipsoid(q, Vector3.zero, new(0.094f, 0.021f, 0.038f));
        return Mathf.Max(leaf, -Sdf.Ellipsoid(q, new(0.012f, -0.019f, 0.006f), new(0.062f, 0.012f, 0.020f))); // 前の面をくぼませる
    }

    static float Skull(Vector3 p)
    {
        var m = Mirror(p);
        var d = Sdf.Ellipsoid(p, new(0, 1.275f, 0.685f), new(0.074f, 0.082f, 0.108f));
        d = Sdf.Join(d, Sdf.Capsule(p, new(0, 1.250f, 0.755f), new(0, 1.193f, 0.893f), 0.058f, 0.041f), 0.05f);  // 鼻すじ
        d = Sdf.Join(d, Sdf.Ellipsoid(m, new(0.022f, 1.183f, 0.905f), new(0.025f, 0.020f, 0.027f)), 0.03f);       // 鼻づら
        d = Sdf.Join(d, Sdf.Ellipsoid(m, new(0.052f, 1.310f, 0.722f), new(0.020f, 0.012f, 0.030f)), 0.02f);       // まぶたの上
        d = Sdf.Join(d, Sdf.Ellipsoid(m, new(0.045f, 1.215f, 0.735f), new(0.026f, 0.036f, 0.048f)), 0.03f);       // 頬
        // 上あごの裏を平らに削り、下あごとの間に口を作る
        var palate = p.y - (1.172f - (p.z - 0.80f) * 0.10f);
        d = p.z > 0.76f ? Sdf.Cut(d, -palate, 0.012f) : d;
        return Sdf.Join(d, Ear(p), 0.018f);
    }

    static float Jaw(Vector3 p)
    {
        var d = Sdf.Join(Sdf.Capsule(p, new(0, 1.172f, 0.725f), new(0, 1.148f, 0.880f), 0.036f, 0.024f), Sdf.Ellipsoid(p, new(0, 1.150f, 0.882f), new(0.029f, 0.017f, 0.024f)), 0.02f);
        return Sdf.Cut(d, p.y - (1.164f - (p.z - 0.80f) * 0.10f), 0.010f);
    }

    static BoneWeight HeadWeight(Vector3 p)
    {
        var ear = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.072f, 0.105f, Mathf.Abs(p.x)));
        return Vtx.FromPairs(new() { [(int)SheepBone.Head] = 1 - ear, [(int)(p.x < 0 ? SheepBone.EarL : SheepBone.EarR)] = ear });
    }

    /// <summary>顔の表面に、骨ばった細かな起伏を付ける。</summary>
    static List<Vtx[]> Subtle(List<Vtx[]> t) => Surface.SmoothNormals(Surface.Deform(t, static v => v.P + v.N * ((Mathf.PerlinNoise(v.P.x * 90 + 9, v.P.z * 60 + v.P.y * 50) - 0.5f) * 0.0016f)));

    // ---- 毛 ----

    /// <summary>その場所の毛の長さ (m)。顔・耳・脚の先は 0。</summary>
    static float WoolLength(Vector3 p)
    {
        // 頭のてっぺんのふさ
        if (p.z > 0.60f && p.y > 1.16f)
        {
            var top = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.292f, 1.330f, p.y + (0.70f - p.z) * 0.55f)) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.062f, 0.085f, Mathf.Abs(p.x))) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.725f, 0.765f, p.z));
            return top * 0.062f;
        }
        var length = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.43f, 0.58f, p.y));
        // 首は上へ行くほど短い
        if (p.z > 0.36f) length *= Mathf.Lerp(1, 0.62f, Mathf.InverseLerp(0.95f, 1.22f, p.y));
        if (p.z < -0.62f) length *= 0.62f;
        // 敷物と乗り手の下は、つぶれている
        length *= 1 - 0.34f * Saddle(p, 0.10f);
        var clump = Mathf.PerlinNoise(p.x * 11 + 31, p.z * 11 + p.y * 9 + 17) * 0.36f + Mathf.PerlinNoise(p.x * 24 + 3, p.z * 24 - p.y * 21 + 50) * 0.16f;
        return SheepShape.Wool * length * (0.74f + clump);
    }

    /// <summary>背中の敷物の範囲。中が 1、edge の幅で外へ 0 になる。</summary>
    static float Saddle(Vector3 p, float edge) =>
        Mathf.Clamp01(ClothEdge(p) / edge + 1);

    /// <summary>敷物の縁までの距離。中が正。</summary>
    static float ClothEdge(Vector3 p) => Mathf.Min(0.25f - Mathf.Abs(p.z + 0.07f), p.y - 0.80f);

    static Mesh Wool(List<Vtx[]> surface)
    {
        surface = Surface.SmoothNormals(surface.ConvertAll(static t => (Vtx[])t.Clone()));
        // 頂点を1つにまとめてから層を重ねる
        Dictionary<Vector3Int, int> index = [];
        List<Vtx> points = [];
        List<int> faces = [];
        foreach (var t in surface)
            foreach (var v in t)
            {
                var key = Vector3Int.RoundToInt(v.P * 20000);
                if (!index.TryGetValue(key, out var i)) { index[key] = i = points.Count; points.Add(v); }
                faces.Add(i);
            }
        var n = points.Count;
        List<Vector3> p = [], normal = [], rest = [];
        List<Vector2> uv = [];
        List<BoneWeight> weight = [];
        List<int> triangles = [];
        for (var layer = 0; layer < Layers; layer++)
        {
            foreach (var v in points)
            {
                p.Add(v.P); normal.Add(v.N); weight.Add(v.W);
                rest.Add(v.P);
                uv.Add(new(layer / (Layers - 1f), WoolLength(v.P)));
            }
            foreach (var i in faces) triangles.Add(i + layer * n);
        }
        var mesh = new Mesh { name = "Wool", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(p); mesh.SetNormals(normal); mesh.SetUVs(0, uv); mesh.SetUVs(1, rest); mesh.SetUVs(2, normal);
        mesh.boneWeights = [.. weight];
        mesh.SetTriangles(triangles, 0);
        mesh.bindposes = Array.ConvertAll(Heads, static x => Matrix4x4.Translate(-x));
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---- 付ける物 ----

    static Mesh Cloth(List<Vtx[]> body)
    {
        static float Lift(Vector3 p) => WoolLength(p) * 0.94f + 0.012f;
        var top = Surface.Clip(Surface.Subdivide(body), static v => ClothEdge(v.P));
        var sheet = top.ConvertAll(static t => Array.ConvertAll(t, static v =>
        {
            v.Uv = new(Mathf.Clamp01(ClothEdge(v.P) / 0.05f), 0.5f);
            v.P += v.N * Lift(v.P);
            return v;
        }));
        Surface.SmoothNormals(sheet);
        // 首輪
        List<Vtx[]> collar = [];
        var (center, turn) = (new Vector3(0, 1.055f, 0.485f), Quaternion.FromToRotation(Vector3.up, new Vector3(0, 0.355f, 0.285f)));
        Ring(collar, center, turn, 0.208f, 0.014f, 0.024f, Only(SheepBone.Neck));
        var mesh = Surface.ToMesh("Cloth", [[.. sheet, .. collar]], Heads);
        // 毛を刈られたら、敷物も体に沿うところまで沈む
        Dictionary<Vector3Int, Vector3> down = [];
        foreach (var t in top) foreach (var v in t) down[Vector3Int.RoundToInt((v.P + v.N * Lift(v.P)) * 20000)] = -v.N * (Lift(v.P) - 0.012f);
        var delta = Array.ConvertAll(mesh.vertices, v => down.TryGetValue(Vector3Int.RoundToInt(v * 20000), out var d) ? d : (center - v) * 0.30f);
        mesh.AddBlendShapeFrame("Shorn", 100, delta, null, null);
        return mesh;
    }

    internal static void Ring(List<Vtx[]> to, Vector3 center, Quaternion turn, float radius, float thickness, float height, BoneWeight weight)
    {
        const int around = 40, section = 8;
        Vtx At(int i, int j)
        {
            float a = i % around * Mathf.PI * 2 / around, b = j % section * Mathf.PI * 2 / section;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            return new() { P = center + turn * (d * (radius + Mathf.Cos(b) * thickness) + Vector3.up * (Mathf.Sin(b) * height)), W = weight, Uv = new(0.5f, 0.5f) };
        }
        List<Vtx[]> ring = [];
        for (var i = 0; i < around; i++)
            for (var j = 0; j < section; j++) { ring.Add([At(i, j), At(i, j + 1), At(i + 1, j)]); ring.Add([At(i + 1, j), At(i, j + 1), At(i + 1, j + 1)]); }
        to.AddRange(Surface.SmoothNormals(ring));
    }

    /// <summary>つぶした球。uv は front から見た位置。</summary>
    internal static List<Vtx[]> Ball(Vector3 center, Vector3 radius, SheepBone bone, int detail, Vector3? front = null)
    {
        List<Vtx[]> result = [];
        var look = Quaternion.LookRotation(front ?? Vector3.forward);
        Vtx At(int i, int j)
        {
            float a = i * Mathf.PI * 2 / (detail * 2), b = j * Mathf.PI / detail;
            var d = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Sin(b) * Mathf.Sin(a), Mathf.Cos(b));
            var uv = d.z > 0 ? new Vector2(d.x * 0.5f + 0.5f, d.y * 0.5f + 0.5f) : new Vector2(0.02f, 0.5f);
            return new() { P = center + Vector3.Scale(look * d, radius), N = Vector3.Scale(look * d, new(1 / radius.x, 1 / radius.y, 1 / radius.z)).normalized, W = Only(bone), Uv = uv };
        }
        for (var i = 0; i < detail * 2; i++)
            for (var j = 0; j < detail; j++)
            {
                if (j > 0) result.Add([At(i, j), At(i, j + 1), At(i + 1, j)]);
                if (j + 1 < detail) result.Add([At(i + 1, j), At(i, j + 1), At(i + 1, j + 1)]);
            }
        return result;
    }

    static List<Vtx[]> Eyes()
    {
        List<Vtx[]> result = [];
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            result.AddRange(Ball(new(side * 0.0565f, 1.283f, 0.738f), Vector3.one * 0.0215f, SheepBone.Head, 14, new(side * 0.80f, 0.08f, 0.60f)));
        return result;
    }

    /// <summary>耳の後ろを回って前へ出る、巻いた角。</summary>
    static List<Vtx[]> Horns()
    {
        List<Vtx[]> result = [];
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            const int steps = 84, around = 12;
            Vector3 Path(float t)
            {
                var a = Mathf.Lerp(70, 455, t) * Mathf.Deg2Rad;
                var r = Mathf.Lerp(0.096f, 0.066f, t);
                return new(side * (0.040f + 0.125f * Mathf.Pow(t, 0.8f)), 1.272f + Mathf.Sin(a) * r, 0.625f + Mathf.Cos(a) * r);
            }
            List<Vtx[]> rows = [];
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                var turn = Quaternion.LookRotation(Path(Mathf.Min(1, t + 0.01f)) - Path(Mathf.Max(0, t - 0.01f)), Vector3.right);
                var ridge = 1 + 0.085f * Mathf.Sin(t * 150);
                var r = Mathf.Lerp(0.036f, 0.004f, Mathf.Pow(t, 1.25f)) * ridge;
                var row = new Vtx[around + 1];
                for (var j = 0; j <= around; j++)
                {
                    var a = j % around * Mathf.PI * 2 / around;
                    row[j] = new() { P = Path(t) + turn * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.82f, 0), W = Only(SheepBone.Head), Uv = new(j / (float)around, t * 9) };
                }
                rows.Add(row);
            }
            List<Vtx[]> sheet = [];
            for (var i = 0; i < steps; i++)
                for (var j = 0; j < around; j++) { sheet.Add([rows[i][j], rows[i][j + 1], rows[i + 1][j]]); sheet.Add([rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]]); }
            result.AddRange(Surface.SmoothNormals(sheet));
        }
        return result;
    }

    static List<Vtx[]> Bell()
    {
        var center = new Vector3(0, 0.880f, 0.675f);
        List<Vtx[]> bell = [];
        ReadOnlySpan<(float y, float r)> profile = [(0.050f, 0.001f), (0.048f, 0.016f), (0.036f, 0.027f), (0.006f, 0.034f), (-0.026f, 0.042f), (-0.036f, 0.050f), (-0.038f, 0.046f), (-0.020f, 0.036f)];
        const int around = 20;
        List<Vtx[]> rows = [];
        foreach (var (y, r) in profile)
        {
            var row = new Vtx[around + 1];
            for (var j = 0; j <= around; j++) { var a = j % around * Mathf.PI * 2 / around; row[j] = new() { P = center + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), W = Only(SheepBone.Neck) }; }
            rows.Add(row);
        }
        for (var i = 0; i + 1 < rows.Count; i++)
            for (var j = 0; j < around; j++) { bell.Add([rows[i][j], rows[i][j + 1], rows[i + 1][j]]); bell.Add([rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]]); }
        Surface.SmoothNormals(bell);
        bell.AddRange(Ball(center + Vector3.down * 0.040f, Vector3.one * 0.013f, SheepBone.Neck, 8));
        Ring(bell, center + Vector3.up * 0.058f, Quaternion.Euler(90, 0, 0), 0.014f, 0.004f, 0.004f, Only(SheepBone.Neck));
        return bell;
    }

    // ---- 材質 ----

    static void Materials(SheepCatalog c)
    {
        var fur = AssetUtil.NormalFromHeight($"{Folder}/Fur_N.png", 256, 2.4f, static (u, v) => AssetUtil.Tile(u, v * 0.3f, 60, 3) * 0.6f + AssetUtil.Tile(u, v, 14, 8) * 0.4f);
        Material Make(string name, float smooth, Texture2D map = null, Texture2D bump = null, float metal = 0, bool both = false) =>
            AssetUtil.Lit($"{Folder}/{name}", Color.white, smooth, metal, map, bump, 0.5f, Color.black, both);
        c.skin = Make("Skin", 0.24f, bump: fur);
        c.dark = Make("Dark", 0.42f);
        c.eye = Make("Eye", 0.92f, AssetUtil.SaveTexture($"{Folder}/Eye.png", 256, 256, static (u, v) =>
        {
            float x = (u - 0.5f) * 2, y = (v - 0.5f) * 2, r = Mathf.Sqrt(x * x + y * y);
            if (new Vector2(x - 0.20f, y - 0.28f).magnitude < 0.09f) return Color.white;
            // 羊の瞳は横に長い
            if (Mathf.Max(Mathf.Abs(x) - 0.34f, Mathf.Abs(y) - 0.13f) < 0) return new Color(0.012f, 0.012f, 0.014f);
            if (r < 0.66f) return Color.Lerp(new(0.86f, 0.60f, 0.20f), new(0.42f, 0.24f, 0.07f), Mathf.InverseLerp(0.3f, 0.66f, r) + (Mathf.PerlinNoise(Mathf.Atan2(y, x) * 5 + 20, r * 5) - 0.5f) * 0.5f);
            return Color.Lerp(new(0.94f, 0.91f, 0.86f), new(0.55f, 0.42f, 0.38f), Mathf.InverseLerp(0.8f, 1, r));
        }, clamp: true));
        c.horn = Make("Horn", 0.36f, AssetUtil.SaveTexture($"{Folder}/Horn.png", 128, 128, static (u, v) =>
            Color.Lerp(new(0.52f, 0.41f, 0.28f), new(0.80f, 0.71f, 0.55f), AssetUtil.Tile(u * 0.4f, v, 18, 4)) * Mathf.Lerp(0.8f, 1.05f, Mathf.Abs(Mathf.Sin(v * Mathf.PI * 4)))));
        c.bellMaterial = AssetUtil.Lit($"{Folder}/Bell", new(0.86f, 0.62f, 0.20f), 0.72f, 0.85f, emission: Color.black, doubleSided: true);
        // 敷物は縁取りを明るくする
        c.clothMaterial = Make("Cloth", 0.12f, AssetUtil.SaveTexture($"{Folder}/Cloth.png", 128, 32, static (u, v) =>
            (u < 0.12f ? 0.55f : u < 0.52f ? 1f : u < 0.62f ? 0.5f : 0.84f + 0.1f * AssetUtil.Tile(u, v, 24, 2)) is var k ? new(k, k, k) : default, clamp: true), both: true);

        // 縮れ。r=束の高さ g=束ごとの明るさ
        var curl = AssetUtil.SaveTexture($"{Folder}/Curl.png", 512, 512, static (u, v) =>
        {
            var warp = new Vector2(AssetUtil.Tile(u, v, 9, 3) - 0.5f, AssetUtil.Tile(u, v, 9, 14) - 0.5f) * 0.055f;
            var (near, id) = Cells(u + warp.x, v + warp.y, 11);
            var (fine, _) = Cells(u - warp.y, v + warp.x, 34);
            var lump = 1 - near * near * 1.05f;
            var swirl = 0.5f + 0.5f * Mathf.Sin(near * 21 + id * 6);
            return new(Mathf.Clamp01(lump * 0.80f + (1 - fine) * 0.26f + swirl * 0.07f - 0.02f), Mathf.Clamp01(id * 0.55f + swirl * 0.18f + (1 - fine) * 0.3f), 0);
        }, linear: true);
        var wool = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Scripts/View/Sheep/Wool.shader"));
        wool.SetTexture("_Curl", curl);
        wool.enableInstancing = false;
        c.woolMaterial = AssetUtil.Save(wool, $"{Folder}/Wool.mat");
    }

    /// <summary>継ぎ目なく繰り返す丸い升目。(一番近い点までの距離 0〜1, 升ごとの乱数)</summary>
    static (float Near, float Id) Cells(float u, float v, int count)
    {
        float x = u * count, y = v * count;
        int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
        var (best, id) = (9f, 0f);
        for (var j = -1; j <= 1; j++)
            for (var i = -1; i <= 1; i++)
            {
                int gx = cx + i, gy = cy + j;
                int hx = ((gx % count) + count) % count, hy = ((gy % count) + count) % count;
                float a = Mathf.Repeat(Mathf.Sin(hx * 127.1f + hy * 311.7f) * 43758.547f, 1), b = Mathf.Repeat(Mathf.Sin(hx * 269.5f + hy * 183.3f) * 43758.547f, 1);
                var d = new Vector2(gx + 0.15f + a * 0.7f - x, gy + 0.15f + b * 0.7f - y).magnitude;
                if (d < best) (best, id) = (d, a);
            }
        return (Mathf.Clamp01(best), id);
    }
}
