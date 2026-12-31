using System;
using System.Collections.Generic;
using SheepDerby.Model.Courses;
using UnityEngine;
using UnityEngine.Rendering;

namespace SheepDerby.Editor.Farm;

/// <summary>コースの周りの地面。道は細かい帯、外は粗い格子で作る。</summary>
public sealed class Terrain
{
    /// <summary>道の外から柵までの幅。rules.csv の Shoulder と同じ。</summary>
    public const float Shoulder = 3;
    /// <summary>柵の外まで帯で覆う幅。</summary>
    const float Beyond = 2.2f;
    const float CellSize = 5, Reach = 340;

    readonly Course course;
    readonly float hills;
    readonly Vector3 center;
    readonly List<(Vector2 P, float Y)> samples = [];

    public Terrain(Course course)
    {
        this.course = course;
        hills = course.Id switch { CourseId.BarnHill => 17, CourseId.GrainRoad => 3, _ => 2.2f };
        var b = new Bounds(U(course.Center(0)), Vector3.zero);
        for (float s = 0; s < course.Length; s += 5) { var p = U(course.Center(s)); b.Encapsulate(p); samples.Add((new(p.x, p.z), p.y)); }
        center = b.center;
    }

    public Vector3 Center => center;
    public static Vector3 U(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>道の中心線からの距離。</summary>
    public (float S, float Distance) Near(Vector3 p)
    {
        var x = course.Nearest(new(p.x, 0, p.z));
        var c = course.Center(x.S);
        return (x.S, new Vector2(p.x - c.X, p.z - c.Z).magnitude);
    }

    /// <summary>道から離れた所の高さ。</summary>
    float Wild(float x, float z)
    {
        // 周りの道の高さを、近いほど強く混ぜる
        var (sum, weight) = (0f, 0f);
        foreach (var (p, y) in samples)
        {
            var d = (p.x - x) * (p.x - x) + (p.y - z) * (p.y - z) + 30;
            var w = 1 / (d * d);
            sum += y * w; weight += w;
        }
        var far = Mathf.InverseLerp(120, 330, new Vector2(x - center.x, z - center.z).magnitude);
        var roll = (Mathf.PerlinNoise(x * 0.011f + 40, z * 0.011f + 7) - 0.45f) * hills + (Mathf.PerlinNoise(x * 0.034f + 3, z * 0.034f + 19) - 0.5f) * hills * 0.22f;
        return sum / weight * (1 - far) + roll * Mathf.Lerp(1, 1.5f, far) - far * 3;
    }

    public float Height(float x, float z)
    {
        var (s, d) = Near(new(x, 0, z));
        return Blend(s, d, x, z);
    }

    float Blend(float s, float d, float x, float z)
    {
        var edge = course.Half(s) + Shoulder + 0.8f;
        return Mathf.Lerp(course.Center(s).Y, Wild(x, z), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(edge, edge + 34, d)));
    }

    // ---- 帯 ----

    /// <summary>道と、その両側の草地。</summary>
    public Mesh Road()
    {
        var n = Mathf.RoundToInt(course.Length);
        ReadOnlySpan<float> across = [-1, -0.8f, -0.55f, -0.36f, -0.15f, 0, 0.15f, 0.36f, 0.55f, 0.8f, 1];
        List<Vector3> p = [];
        List<Vector2> uv = [], place = [];
        List<Color> color = [];
        List<int> triangles = [];
        var columns = across.Length + 8;
        var repeat = Mathf.Round(course.Length / 3.2f) * 3.2f / course.Length; // 1周で模様がつながる長さに直す
        for (var i = 0; i <= n; i++)
        {
            var s = i / (float)n * course.Length;
            var (c, right, half) = (U(course.Center(s % course.Length)), U(course.Right(s % course.Length)), course.Half(s % course.Length));
            void Add(float side, float drop, float road)
            {
                var at = c + right * side;
                var d = Mathf.Abs(side);
                at.y = d <= half + Shoulder + 0.8f ? c.y : Blend(s % course.Length, d, at.x, at.z);
                // 道は真ん中がわずかに高く、草地は少しでこぼこ
                if (d < half) at.y += 0; else at.y += (Mathf.PerlinNoise(at.x * 0.6f, at.z * 0.6f) - 0.5f) * 0.10f * Mathf.Clamp01((d - half) / 1.2f);
                at.y -= drop;
                p.Add(at);
                uv.Add(new(side, s * repeat));
                place.Add(new(at.x, at.z));
                var rut = Mathf.Max(Mathf.Exp(-Mathf.Pow((d - half * 0.42f) / 0.7f, 2)), 0);
                var wear = Mathf.PerlinNoise(at.x * 0.13f + 9, at.z * 0.13f + 4);
                // 街道は真ん中に草が残る
                if (course.Id is CourseId.GrainRoad && d < half * 0.10f) road = Mathf.Min(road, 0.30f + wear * 0.35f);
                color.Add(new(Mathf.Clamp01(road), rut * (0.5f + wear), 0, 1));
            }
            var outer = half + Shoulder + Beyond;
            Add(-outer, 0.8f, 0); Add(-outer, 0, 0); Add(-half - Shoulder, 0, 0.02f); Add(-half - 1.1f, 0, 0.18f);
            foreach (var a in across) Add(a * half, 0, Mathf.Abs(a) == 1 ? 0.60f : 1);
            Add(half + 1.1f, 0, 0.18f); Add(half + Shoulder, 0, 0.02f); Add(outer, 0, 0); Add(outer, 0.8f, 0);
            if (i == n) break;
            for (var j = 0; j + 1 < columns; j++)
            {
                var a = i * columns + j;
                triangles.AddRange([a, a + columns, a + 1, a + 1, a + columns, a + columns + 1]);
            }
        }
        return Make("Road", p, uv, place, color, triangles);
    }

    static Mesh Make(string name, List<Vector3> p, List<Vector2> uv, List<Vector2> place, List<Color> color, List<int> triangles)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(p); mesh.SetUVs(0, uv); mesh.SetUVs(1, place); mesh.SetColors(color); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>道の帯の外。帯の下になる所は、突き抜けないよう沈める。</summary>
    public Mesh Land()
    {
        var n = Mathf.CeilToInt(Reach * 2 / CellSize);
        List<Vector3> p = [];
        List<Vector2> uv = [], place = [];
        List<Color> color = [];
        List<int> triangles = [];
        for (var j = 0; j <= n; j++)
            for (var i = 0; i <= n; i++)
            {
                float x = center.x - Reach + i * CellSize, z = center.z - Reach + j * CellSize;
                var (s, d) = Near(new(x, 0, z));
                var y = Blend(s, d, x, z);
                var outer = course.Half(s) + Shoulder + Beyond;
                if (d < outer + CellSize * 0.9f) y -= Mathf.Lerp(1.3f, 0.12f, Mathf.InverseLerp(outer - 1, outer + CellSize * 0.9f, d));
                p.Add(new(x, y, z)); uv.Add(new(x, z)); place.Add(new(x, z)); color.Add(new(0, 0, 0, 1));
                if (i == n || j == n) continue;
                var a = j * (n + 1) + i;
                triangles.AddRange([a, a + n + 1, a + 1, a + 1, a + n + 1, a + n + 2]);
            }
        return Make("Land", p, uv, place, color, triangles);
    }

    /// <summary>道の上に貼る薄い帯。ぬかるみやクローバーに使う。</summary>
    public Mesh Patch(string name, Patch area, float lift, bool ragged)
    {
        List<Vector3> p = [];
        List<Vector2> uv = [];
        List<Color> color = [];
        List<int> triangles = [];
        const int columns = 12;
        var n = Mathf.Max(4, Mathf.RoundToInt(area.Length * 2));
        for (var i = 0; i <= n; i++)
        {
            var t = i / (float)n;
            for (var j = 0; j <= columns; j++)
            {
                var a = j / (float)columns * 2 - 1;
                var at = U(course.At(area.S + t * area.Length, area.Side + a * area.HalfWidth));
                p.Add(at + Vector3.up * lift);
                uv.Add(new(a * 0.5f + 0.5f, t));
                var edge = Mathf.Min(1 - Mathf.Abs(a), Mathf.Min(t, 1 - t) * area.Length / area.HalfWidth);
                color.Add(new(1, 1, 1, ragged ? Mathf.Clamp01(edge * 3.2f + (Mathf.PerlinNoise(at.x * 0.9f, at.z * 0.9f) - 0.55f) * 1.5f) : 1));
                if (i == n || j == columns) continue;
                var k = i * (columns + 1) + j;
                triangles.AddRange([k, k + columns + 1, k + 1, k + 1, k + columns + 1, k + columns + 2]);
            }
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(p); mesh.SetUVs(0, uv); mesh.SetColors(color); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        return mesh;
    }
}
