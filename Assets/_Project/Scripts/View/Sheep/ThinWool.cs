using System;
using System.Collections.Generic;
using UnityEngine;

namespace SheepDerby.View.Sheep;

/// <summary>スマホ用に、羊の毛の層を間引いた形を作る。毛は羊の三角形のほとんどを占める。</summary>
public static class ThinWool
{
    static readonly int[] Racer = [0, 3, 5, 7, 10], Crowd = [0, 4, 8];
    static readonly Dictionary<(Mesh, bool), Mesh> made = [];

    /// <param name="full">SheepBuilder が作った毛。層ごとに、同じ数の頂点と三角形が下から順に並ぶ</param>
    /// <param name="layers">full の層の数</param>
    public static Mesh Of(Mesh full, int layers, bool crowd)
    {
        if (made.TryGetValue((full, crowd), out var mesh) && mesh != null) return mesh;
        var keep = crowd ? Crowd : Racer;
        var (points, triangles) = (full.vertexCount / layers, full.triangles);
        var each = triangles.Length / layers;
        T[] Pick<T>(T[] all)
        {
            var some = new T[keep.Length * points];
            for (var k = 0; k < keep.Length; k++) Array.Copy(all, keep[k] * points, some, k * points, points);
            return some;
        }
        var faces = new int[keep.Length * each];
        for (var i = 0; i < faces.Length; i++) { var k = i / each; faces[i] = triangles[keep[k] * each + i % each] + (k - keep[k]) * points; }
        mesh = new Mesh { name = full.name + "Thin", vertices = Pick(full.vertices), normals = Pick(full.normals), uv = Pick(full.uv), boneWeights = Pick(full.boneWeights), bindposes = full.bindposes };
        List<Vector3> rest = [];
        for (var channel = 1; channel <= 2; channel++) { full.GetUVs(channel, rest); mesh.SetUVs(channel, Pick(rest.ToArray())); }
        mesh.triangles = faces;
        mesh.bounds = full.bounds;
        return made[(full, crowd)] = mesh;
    }
}
