using System;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

public enum ShapeKind : byte { Slab, Spark, Gear, Arc }

/// <summary>
/// 画面の図形。斜めの板、きらめき、歯車、弧を画像なしのメッシュで描く。
/// どの大きさや角度でもギザギザに見えないよう、縁に1画素分のぼかしを足す。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class Shape : MaskableGraphic
{
    const int Steps = 96;

    public ShapeKind Kind { get; set; }
    /// <summary>斜めの板の傾き（高さ1あたり右へずれる量）。</summary>
    public float Lean { get; set; } = UiKit.Lean;
    /// <summary>斜めの板の右端の高さ。1 で平行、0 でくさび形。</summary>
    public float Taper { get; set; } = 1;
    /// <summary>弧の太さと、1周のうち描く割合。</summary>
    public (float Width, float Sweep) Arc { get; set; } = (6, 1);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        if (r.width <= 0 || r.height <= 0) return;
        var (c, radius) = (r.center, Mathf.Min(r.width, r.height) * 0.5f);
        static Vector2 Dir(float turn) => new(Mathf.Cos(turn * Mathf.PI * 2), Mathf.Sin(turn * Mathf.PI * 2));
        switch (Kind)
        {
            case ShapeKind.Slab:
            {
                var (shift, right) = (Lean * r.height * 0.5f, r.height * 0.5f * Taper);
                Fan(vh, [new(r.xMin - shift, r.yMin), new(r.xMax - Lean * right, c.y - right), new(r.xMax + Lean * right, c.y + right), new(r.xMin + shift, r.yMax)]);
                break;
            }
            case ShapeKind.Spark:
            {
                Span<Vector2> points = stackalloc Vector2[48];
                for (var i = 0; i < points.Length; i++)
                {
                    var d = Dir(i / (float)points.Length);
                    points[i] = c + new Vector2(d.x * d.x * d.x * r.width, d.y * d.y * d.y * r.height) * 0.5f;
                }
                Fan(vh, points);
                break;
            }
            case ShapeKind.Gear:
            {
                const int teeth = 12;
                ReadOnlySpan<float> cuts = [0.02f, 0.14f, 0.22f, 0.30f, 0.38f, 0.50f, 0.67f, 0.84f]; // 歯1つ分の角度の刻み。2〜5番目が歯の先
                Span<Vector2> outer = stackalloc Vector2[teeth * cuts.Length + 1], inner = stackalloc Vector2[teeth * cuts.Length + 1];
                for (var i = 0; i < outer.Length; i++)
                {
                    var (tooth, k) = (i / cuts.Length, i % cuts.Length);
                    var d = Dir((tooth + cuts[k]) / teeth);
                    outer[i] = c + d * (radius * (k is >= 1 and <= 4 ? 1 : 0.84f));
                    inner[i] = c + d * (radius * 0.46f);
                }
                Strip(vh, outer, inner);
                break;
            }
            case ShapeKind.Arc:
            {
                Span<Vector2> outer = stackalloc Vector2[Steps + 1], inner = stackalloc Vector2[Steps + 1];
                for (var i = 0; i <= Steps; i++)
                {
                    var d = Dir(i / (float)Steps * Arc.Sweep);
                    (outer[i], inner[i]) = (c + d * radius, c + d * (radius - Arc.Width));
                }
                Strip(vh, outer, inner);
                break;
            }
        }
    }

    float Feather => canvas != null && canvas.scaleFactor > 0 ? 0.6f / canvas.scaleFactor : 0.6f;

    void Vertex(VertexHelper vh, Vector2 at, bool solid)
    {
        Color32 tint = color;
        if (!solid) tint.a = 0;
        vh.AddVert(at, tint, Vector4.zero);
    }

    static void Quad(VertexHelper vh, int a, int b, int c, int d)
    {
        vh.AddTriangle(a, b, c);
        vh.AddTriangle(c, b, d);
    }

    /// <summary>中心からどの頂点も見通せる輪郭（左回り）を塗る。</summary>
    void Fan(VertexHelper vh, ReadOnlySpan<Vector2> points)
    {
        var (feather, center) = (Feather, Vector2.zero);
        foreach (var p in points) center += p / points.Length;
        Vertex(vh, center, true);
        for (var i = 0; i < points.Length; i++)
        {
            var (before, at, after) = (points[(i + points.Length - 1) % points.Length], points[i], points[(i + 1) % points.Length]);
            Vector2 a = (at - before).normalized, b = (after - at).normalized;
            var normal = new Vector2(a.y + b.y, -a.x - b.x);
            var size = Mathf.Max(normal.sqrMagnitude * 0.5f, 0.4f); // とがった角でぼかしが伸びすぎないようにする
            Vertex(vh, at - normal * (feather / size), true);
            Vertex(vh, at + normal * (feather / size), false);
        }
        for (var i = 0; i < points.Length; i++)
        {
            var (here, next) = (1 + i * 2, 1 + (i + 1) % points.Length * 2);
            vh.AddTriangle(0, here, next);
            Quad(vh, here, here + 1, next, next + 1);
        }
    }

    /// <summary>外と内の線の間を帯で塗る。</summary>
    void Strip(VertexHelper vh, ReadOnlySpan<Vector2> outer, ReadOnlySpan<Vector2> inner)
    {
        var feather = Feather;
        for (var i = 0; i < outer.Length; i++)
        {
            var d = (outer[i] - inner[i]).normalized * feather;
            Vertex(vh, outer[i] + d, false);
            Vertex(vh, outer[i] - d, true);
            Vertex(vh, inner[i] + d, true);
            Vertex(vh, inner[i] - d, false);
            if (i == 0) continue;
            var (a, b) = (i * 4 - 4, i * 4);
            for (var k = 0; k < 3; k++) Quad(vh, a + k, b + k, a + k + 1, b + k + 1);
        }
    }
}
