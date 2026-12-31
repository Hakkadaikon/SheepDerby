using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SheepDerby.Editor.Farm;

/// <summary>切り抜きの板をまとめて1つのメッシュにする。広い所に散らばるので、区画ごとに分ける。</summary>
public sealed class PlantBatch(float block)
{
    sealed class Part { public readonly List<Vector3> P = [], N = []; public readonly List<Vector2> Uv = []; public readonly List<Color> C = []; public readonly List<int> I = []; }

    readonly Dictionary<Vector2Int, Part> parts = [];

    /// <param name="sway">上の端の揺れやすさ</param>
    public void Card(Vector3 bottomLeft, Vector3 bottomRight, Vector3 up, Rect uv, Vector3 normal, float shade, float sway, float bottomShade = 0.62f, float bottomSway = 0)
    {
        var key = Vector2Int.FloorToInt(new Vector2(bottomLeft.x, bottomLeft.z) / block);
        if (!parts.TryGetValue(key, out var x)) parts[key] = x = new();
        var i = x.P.Count;
        x.P.AddRange([bottomLeft, bottomLeft + up, bottomRight + up, bottomRight]);
        for (var k = 0; k < 4; k++) x.N.Add(normal);
        x.Uv.AddRange([uv.min, new(uv.xMin, uv.yMax), uv.max, new(uv.xMax, uv.yMin)]);
        Color low = new(bottomSway, shade * bottomShade, 0, 1), high = new(sway, shade, 0, 1);
        x.C.AddRange([low, high, high, low]);
        x.I.AddRange([i, i + 1, i + 2, i, i + 2, i + 3]);
    }

    /// <summary>十字に組んだ草の株。</summary>
    public void Tuft(Vector3 at, float size, float yaw, int kind, float shade)
    {
        for (var k = 0; k < 2; k++)
        {
            var side = Quaternion.Euler(0, yaw + k * 90, 0) * Vector3.right * (size * 0.5f);
            Card(at - side, at + side, Vector3.up * size, new(kind * 0.25f, 0, 0.25f, 1), Vector3.up, shade, 0.7f);
        }
    }

    public void ToObjects(string name, Transform parent, Material material, MeshStore store, bool shadows)
    {
        foreach (var (key, x) in parts)
        {
            var mesh = new Mesh { name = $"{name}{key.x}_{key.y}", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(x.P); mesh.SetNormals(x.N); mesh.SetUVs(0, x.Uv); mesh.SetColors(x.C); mesh.SetTriangles(x.I, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = store.Save(mesh);
            var r = go.GetComponent<MeshRenderer>();
            (r.sharedMaterial, r.shadowCastingMode) = (material, shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
        }
    }
}
