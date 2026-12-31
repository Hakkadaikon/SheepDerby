using System;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>
/// 光る縁の付いた暗いガラス板。角は斜めに落とすか丸める。画像を使わずメッシュで描くので、どの大きさでも線の太さが変わらない。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class Glass : MaskableGraphic
{
    const int RoundSteps = 7;

    /// <summary>角を落とす長さ、または丸みの半径。</summary>
    public float Corner { get; set; } = 20;
    public bool Round { get; set; }
    public Color Top { get; private set; }
    public Color Bottom { get; private set; }
    public Color Line { get; private set; }
    public float LineWidth { get; set; } = 2;
    /// <summary>縁から内外へにじむ光の幅。</summary>
    public float Glow { get; set; }
    /// <summary>四隅だけ太く光らせる線の長さ。0 で無し。</summary>
    public float Bracket { get; set; }

    public Glass Tint(Color top, Color bottom, Color line, float glow)
    {
        if (top == Top && bottom == Bottom && line == Line && glow == Glow) return this;
        (Top, Bottom, Line, Glow) = (top, bottom, line, glow);
        SetVerticesDirty();
        return this;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        if (r.width <= 0 || r.height <= 0) return;
        var soft = canvas != null && canvas.scaleFactor > 0 ? 0.6f / canvas.scaleFactor : 0.6f;
        var count = Round ? RoundSteps * 4 : 8;
        var glow = Mathf.Min(Glow, Mathf.Min(r.width, r.height) * 0.32f); // 小さな板では、内側の光が向かいの縁まで届かないようにする
        if (glow > 0)
        {
            // 外へは遠くまで淡く、内へは近くだけ強く光らせる
            Ring(vh, r, count, [(-glow, 0), (-glow * 0.45f, 0.10f), (0, 0.38f)]);
            Fill(vh, r, count, soft);
            Ring(vh, r, count, [(0, 0.40f), (glow * 0.5f, 0.12f), (glow * 1.3f, 0)]);
        }
        else Fill(vh, r, count, soft);
        if (LineWidth > 0) Ring(vh, r, count, [(-soft, 0), (soft, 1), (LineWidth - soft, 1), (LineWidth + soft, 0)]);
        if (Bracket > 0) Brackets(vh, r, soft);
    }

    /// <summary>縁から inset だけ内側の輪郭。右上の角から左回り。</summary>
    void Outline(Rect r, float inset, Span<Vector2> points)
    {
        r = new(r.x + inset, r.y + inset, r.width - inset * 2, r.height - inset * 2);
        var size = Mathf.Clamp(Corner - inset * (Round ? 1 : 0.586f), 0, Mathf.Min(r.width, r.height) * 0.5f);
        var each = points.Length / 4;
        for (var i = 0; i < points.Length; i++)
        {
            var (corner, k) = (i / each, i % each);
            var (right, up) = (corner is 0 or 3, corner is 0 or 1);
            Vector2 center = new(right ? r.xMax - size : r.xMin + size, up ? r.yMax - size : r.yMin + size);
            var a = (corner + k / (each - 1f)) * Mathf.PI * 0.5f;
            points[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size;
        }
    }

    void Fill(VertexHelper vh, Rect r, int count, float soft)
    {
        if (Top.a <= 0 && Bottom.a <= 0) return;
        Span<Vector2> inner = stackalloc Vector2[count], outer = stackalloc Vector2[count];
        Outline(r, soft, inner);
        Outline(r, -soft, outer);
        var start = vh.currentVertCount;
        Color At(Vector2 p) => Color.Lerp(Bottom, Top, Mathf.InverseLerp(r.yMin, r.yMax, p.y));
        vh.AddVert(r.center, At(r.center) * color, Vector4.zero);
        for (var i = 0; i < count; i++)
        {
            var c = At(inner[i]) * color;
            vh.AddVert(inner[i], c, Vector4.zero);
            c.a = 0;
            vh.AddVert(outer[i], c, Vector4.zero);
        }
        for (var i = 0; i < count; i++)
        {
            var (here, next) = (start + 1 + i * 2, start + 1 + (i + 1) % count * 2);
            vh.AddTriangle(start, here, next);
            Quad(vh, here, here + 1, next, next + 1);
        }
    }

    /// <summary>内側へ順に並べた (縁からの距離, 濃さ) を、輪になった帯でつなぐ。</summary>
    void Ring(VertexHelper vh, Rect r, int count, ReadOnlySpan<(float Inset, float Alpha)> steps)
    {
        Span<Vector2> points = stackalloc Vector2[count];
        var start = vh.currentVertCount;
        for (var s = 0; s < steps.Length; s++)
        {
            Outline(r, steps[s].Inset, points);
            var c = Line * color;
            c.a *= steps[s].Alpha;
            foreach (var p in points) vh.AddVert(p, c, Vector4.zero);
            if (s == 0) continue;
            var row = start + s * count;
            for (var i = 0; i < count; i++) Quad(vh, row - count + i, row + i, row - count + (i + 1) % count, row + (i + 1) % count);
        }
    }

    /// <summary>四隅の太い線。落とした角に沿って、両側へ少し伸ばす。</summary>
    void Brackets(VertexHelper vh, Rect r, float soft)
    {
        Span<Vector2> points = stackalloc Vector2[8];
        ReadOnlySpan<(float Inset, float Alpha)> steps = [(-1 - soft, 0), (-1, 1), (3.5f, 1), (3.5f + soft, 0)];
        var start = vh.currentVertCount;
        for (var s = 0; s < steps.Length; s++)
        {
            Outline(r, steps[s].Inset, points);
            var c = Color.Lerp(Line, Color.white, 0.35f) * color;
            c.a = color.a * steps[s].Alpha;
            for (var k = 0; k < 4; k++)
            {
                Vector2 a = points[k * 2], b = points[k * 2 + 1];
                Vector2 before = k switch { 0 => Vector2.down, 1 => Vector2.right, 2 => Vector2.up, _ => Vector2.left }, after = k switch { 0 => Vector2.left, 1 => Vector2.down, 2 => Vector2.right, _ => Vector2.up };
                foreach (var p in (ReadOnlySpan<Vector2>)[a + before * Bracket, a, b, b + after * Bracket]) vh.AddVert(p, c, Vector4.zero);
                if (s == 0) continue;
                var row = start + s * 16 + k * 4;
                for (var i = 0; i < 3; i++) Quad(vh, row - 16 + i, row + i, row - 15 + i, row + 1 + i);
            }
        }
    }

    static void Quad(VertexHelper vh, int a, int b, int c, int d)
    {
        vh.AddTriangle(a, b, c);
        vh.AddTriangle(c, b, d);
    }
}
