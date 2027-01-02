using System;
using System.Collections.Generic;
using System.IO;
using SheepDerby.View.Characters;
using SheepDerby.View.Sheep;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor;

/// <summary>
/// スマホのブラウザ用に、頂点を減らした羊と人の形を作る。
/// ブラウザでは骨で動く形を毎コマ CPU で計算して送るので、頂点の数がそのまま重さになる。
/// </summary>
public static class LightMeshes
{
    const string Folder = "Light";
    /// <summary>残す毛の層。走者の羊と、ほかの羊。影を落とす 7 番は走者に要る。</summary>
    static readonly int[] RacerWool = [0, 3, 5, 7, 10], CrowdWool = [0, 4, 8];

    [MenuItem("Tools/おっさん羊ダービー/スマホ用の形を再生成")]
    public static void Build()
    {
        Directory.CreateDirectory($"{AssetUtil.Root}/{Folder}");
        AssetDatabase.Refresh();
        foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(SheepCatalog))) Sheep(AssetDatabase.LoadAssetAtPath<SheepCatalog>(AssetDatabase.GUIDToAssetPath(guid)));
        foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(CharacterCatalog))) Riders(AssetDatabase.LoadAssetAtPath<CharacterCatalog>(AssetDatabase.GUIDToAssetPath(guid)));
        AssetDatabase.SaveAssets();
    }

    static void Sheep(SheepCatalog c)
    {
        var who = c.name.Replace("Catalog", "");
        c.lightBody = Save(c.body, who, 800);
        c.lightFace = Save(c.face, who, 2000);
        c.lightHooves = Save(c.hooves, who, 250);
        c.lightEyes = Save(c.eyes, who, 300);
        c.lightCloth = Save(c.cloth, who, 1000);
        c.lightBell = Save(c.bell, who, 250);
        c.lightHorns = Save(c.horns, who, 800);
        if (c.wool != null)
        {
            // 1番下の層だけを簡単にし、それを必要な層の数だけ重ねる
            var all = c.wool.triangles;
            var skin = Simplify(Pick(c.wool, all.AsSpan(0, all.Length / SheepShape.WoolLayers).ToArray()), 2400);
            c.lightWool = Store(Stack(skin, RacerWool), who + "Wool");
            c.lightCrowd = Store(Stack(skin, CrowdWool), who + "Crowd");
        }
        EditorUtility.SetDirty(c);
    }

    static void Riders(CharacterCatalog c)
    {
        for (var who = 0; who < c.riders.Length; who++)
            for (var i = 0; i < c.riders[who].parts.Length; i++)
            {
                ref var part = ref c.riders[who].parts[i];
                part.light = Save(part.mesh, "Rider" + who, part.name switch { "Skin" => 3200, "Clothes" => 2200, "Hair" or "Mustache" => 900, "Hat" or "Shoes" or "Pants" or "Apron" => 800, _ => 400 });
            }
        EditorUtility.SetDirty(c);
    }

    static Mesh Save(Mesh full, string who, int triangles) => full == null ? null : Store(Simplify(full, triangles), who + full.name.TrimStart('0', '1', '2', '3'));

    static Mesh Store(Mesh mesh, string name)
    {
        Debug.Log($"[SD] light {name} 頂点={mesh.vertexCount} 面={mesh.triangles.Length / 3}");
        return AssetUtil.Save(mesh, $"{Folder}/{name}.asset");
    }

    /// <summary>面の数が triangles 以下になるまで形を簡単にする。</summary>
    static Mesh Simplify(Mesh full, int triangles)
    {
        var work = UnityEngine.Object.Instantiate(full);
        MeshLodUtility.GenerateMeshLods(work, -1);
        var level = 0;
        while (level < work.lodCount - 1 && work.GetIndexCount(0, level) > triangles * 3) level++;
        var faces = work.GetTriangles(0, level, true);
        UnityEngine.Object.DestroyImmediate(work);
        return Pick(full, faces);
    }

    /// <summary>faces で使う頂点だけを抜き出す。</summary>
    static Mesh Pick(Mesh full, int[] faces)
    {
        Dictionary<int, int> index = [];
        List<int> used = [];
        var triangles = Array.ConvertAll(faces, i =>
        {
            if (index.TryGetValue(i, out var at)) return at;
            used.Add(i);
            return index[i] = used.Count - 1;
        });
        T[] Take<T>(T[] all) => all.Length == 0 ? [] : [.. used.ConvertAll(i => all[i])];
        var mesh = new Mesh { name = full.name, vertices = Take(full.vertices), normals = Take(full.normals), tangents = Take(full.tangents), boneWeights = Take(full.boneWeights), bindposes = full.bindposes };
        for (var channel = 0; channel < 3; channel++)
        {
            List<Vector4> uv = [];
            full.GetUVs(channel, uv);
            if (uv.Count > 0) mesh.SetUVs(channel, Take(uv.ToArray()));
        }
        mesh.triangles = triangles;
        for (var shape = 0; shape < full.blendShapeCount; shape++)
        {
            var delta = new Vector3[full.vertexCount];
            full.GetBlendShapeFrameVertices(shape, 0, delta, null, null);
            mesh.AddBlendShapeFrame(full.GetBlendShapeName(shape), full.GetBlendShapeFrameWeight(shape, 0), Take(delta), null, null);
        }
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>1層分の毛を、layers の高さに重ねる。</summary>
    static Mesh Stack(Mesh skin, int[] layers)
    {
        T[] Repeat<T>(T[] one) { List<T> all = []; foreach (var _ in layers) all.AddRange(one); return [.. all]; }
        var (n, uv, triangles) = (skin.vertexCount, Repeat(skin.uv), Repeat(skin.triangles));
        var each = triangles.Length / layers.Length;
        for (var i = 0; i < uv.Length; i++) uv[i].x = layers[i / n] / (SheepShape.WoolLayers - 1f);
        for (var i = 0; i < triangles.Length; i++) triangles[i] += i / each * n;
        var mesh = new Mesh { name = skin.name, vertices = Repeat(skin.vertices), normals = Repeat(skin.normals), uv = uv, boneWeights = Repeat(skin.boneWeights), bindposes = skin.bindposes };
        for (var channel = 1; channel < 3; channel++)
        {
            List<Vector3> one = [];
            skin.GetUVs(channel, one);
            mesh.SetUVs(channel, Repeat(one.ToArray()));
        }
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}
