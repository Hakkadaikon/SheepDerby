using SheepDerby.Model.Courses;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>上から見たコースの線。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CourseMap : MaskableGraphic
{
    const int Steps = 180;

    float scale;
    Vector2 center;

    public Course Course
    {
        get;
        set
        {
            if (field == value || value is null) return;
            field = value;
            raycastTarget = false;
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            for (var i = 0; i < Steps; i++) { var p = Flat(i / (float)Steps * value.Length); (low, high) = (Vector2.Min(low, p), Vector2.Max(high, p)); }
            center = (low + high) / 2;
            scale = rectTransform.rect.width * 0.92f / Mathf.Max(high.x - low.x, high.y - low.y);
            SetVerticesDirty();
        }
    }

    Vector2 Flat(float s) { var c = Course.Center(s); return new(c.X, c.Z); }

    /// <summary>コースの上の位置を、この絵の中の位置に直す。</summary>
    public Vector2 Point(Vector3 world) => (new Vector2(world.x, world.z) - center) * scale + rectTransform.rect.center;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Course is null) return;
        Band(vh, 9, new Color32(12, 24, 18, 220));
        Band(vh, 5.4f, Color.white);
        // スタートの線
        var (at, right) = (Flat(0), Course.Right(0));
        var side = new Vector2(right.X, right.Z) * 12;
        var ahead = new Vector2(-right.Z, right.X) * 3;
        Quad(vh, At(at) - side - ahead, At(at) - side + ahead, At(at) + side + ahead, At(at) + side - ahead, UiKit.Red);
    }

    Vector2 At(Vector2 p) => (p - center) * scale + rectTransform.rect.center;

    static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
    {
        var n = vh.currentVertCount;
        foreach (var p in (System.ReadOnlySpan<Vector2>)[a, b, c, d]) vh.AddVert(p, color, Vector4.zero);
        vh.AddTriangle(n, n + 1, n + 2);
        vh.AddTriangle(n, n + 2, n + 3);
    }

    void Band(VertexHelper vh, float half, Color32 color)
    {
        var start = vh.currentVertCount;
        for (var i = 0; i <= Steps; i++)
        {
            var s = i / (float)Steps * Course.Length;
            var r = Course.Right(s);
            var (p, side) = (At(Flat(s)), new Vector2(r.X, r.Z) * half);
            vh.AddVert(p - side, color, Vector4.zero);
            vh.AddVert(p + side, color, Vector4.zero);
            if (i == 0) continue;
            var n = start + i * 2;
            vh.AddTriangle(n - 2, n, n - 1);
            vh.AddTriangle(n - 1, n, n + 1);
        }
    }
}
