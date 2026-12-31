using System;
using UnityEngine;

namespace SheepDerby.View;

public enum Icon : byte { Sheep, Trophy, Flag, Watch, Book, Gear, Exit, Back, Speaker, Camera, Play, Retry, Close, Bolt, Star }

/// <summary>画面の小さな絵記号。図形を式で組み合わせて1度だけ描く。</summary>
public static class Icons
{
    const int Size = 128;
    static readonly Sprite[] made = new Sprite[Enum.GetValues(typeof(Icon)).Length];
    static Sprite disc, ring, fade, grid;

    public static Sprite Of(Icon icon) => made[(int)icon] != null ? made[(int)icon] : made[(int)icon] = Draw(Size, (x, y) => Distance(icon, new(x, y)));
    public static Sprite Disc => disc != null ? disc : disc = Draw(256, static (x, y) => new Vector2(x, y).magnitude - 0.985f);
    public static Sprite Ring => ring != null ? ring : ring = Draw(256, static (x, y) => Mathf.Abs(new Vector2(x, y).magnitude - 0.965f) - 0.012f);
    /// <summary>左から右へ消えていく帯。</summary>
    public static Sprite Fade => fade != null ? fade : fade = Bake(64, 4, static (x, _) => 1 - (x + 0.5f) / 64);
    /// <summary>ガラスの面に敷く、淡い方眼。</summary>
    public static Sprite Grid => grid != null ? grid : grid = Bake(32, 32, static (x, y) => x == 0 || y == 0 ? 1 : 0);

    static Sprite Draw(int size, Func<float, float, float> distance) =>
        Bake(size, size, (x, y) => 0.5f - distance((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1) * size * 0.5f);

    static Sprite Bake(int w, int h, Func<int, int, float> alpha)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = w == 32 ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        var px = new Color32[w * h];
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) px[y * w + x] = new(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255));
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new(0, 0, w, h), new(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
    }

    // ---- 図形までの距離。負が内側。座標は -1〜1、上が正 ----

    static float Circle(Vector2 p, float x, float y, float r) => (p - new Vector2(x, y)).magnitude - r;
    static float Box(Vector2 p, float x, float y, float w, float h, float round = 0.04f)
    {
        Vector2 d = new(Mathf.Abs(p.x - x) - w + round, Mathf.Abs(p.y - y) - h + round);
        return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - round;
    }
    static float Stroke(Vector2 p, float ax, float ay, float bx, float by, float r)
    {
        Vector2 a = new(ax, ay), ab = new Vector2(bx, by) - a;
        return (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude - r;
    }
    static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        static float Side(Vector2 p, Vector2 a, Vector2 b) { var d = (b - a).normalized; return (p.x - a.x) * d.y - (p.y - a.y) * d.x; }
        return Mathf.Max(Side(p, a, b), Mathf.Max(Side(p, b, c), Side(p, c, a))) - 0.03f; // 頂点は左回り
    }
    static float Any(params float[] d) => Mathf.Min(d);
    static float Cut(float d, float hole) => Mathf.Max(d, -hole);
    /// <summary>右側に開いた音の弧。</summary>
    static float Wave(Vector2 p, float r) => Mathf.Max(Mathf.Abs(Circle(p, 0.02f, 0, r)) - 0.055f, Mathf.Abs(p.y) - (p.x - 0.02f) * 1.1f);

    static float Distance(Icon icon, Vector2 p)
    {
        switch (icon)
        {
            case Icon.Sheep:
            {
                var wool = Any(Circle(p, -0.42f, 0.14f, 0.27f), Circle(p, -0.14f, 0.27f, 0.28f), Circle(p, 0.16f, 0.24f, 0.27f), Circle(p, 0.34f, 0.03f, 0.25f), Circle(p, -0.50f, -0.08f, 0.25f), Circle(p, -0.24f, -0.20f, 0.26f), Circle(p, 0.08f, -0.20f, 0.26f), Box(p, -0.08f, 0, 0.4f, 0.24f));
                var head = Any(Stroke(p, 0.56f, 0.36f, 0.72f, 0.14f, 0.15f), Stroke(p, 0.50f, 0.46f, 0.36f, 0.40f, 0.06f));
                var legs = Any(Stroke(p, -0.42f, -0.3f, -0.42f, -0.72f, 0.07f), Stroke(p, -0.18f, -0.3f, -0.18f, -0.72f, 0.07f), Stroke(p, 0.08f, -0.3f, 0.08f, -0.72f, 0.07f), Stroke(p, 0.28f, -0.2f, 0.28f, -0.72f, 0.07f));
                return Mathf.Min(Cut(Mathf.Min(wool, legs), head - 0.06f), head);
            }
            case Icon.Trophy:
            {
                var cup = Mathf.Max(Any(Box(p, 0, 0.45f, 0.40f, 0.30f), Circle(p, 0, 0.16f, 0.40f)), p.y - 0.74f);
                var ears = Mathf.Max(Mathf.Abs(Box(p, 0, 0.40f, 0.62f, 0.24f, 0.2f)) - 0.05f, 0.36f - Mathf.Abs(p.x));
                return Any(cup, ears, Box(p, 0, -0.38f, 0.07f, 0.2f), Box(p, 0, -0.64f, 0.34f, 0.09f));
            }
            case Icon.Flag:
            {
                var cloth = Mathf.Max(Mathf.Abs(p.y - 0.30f - Mathf.Sin(p.x * 4.2f + 0.6f) * 0.09f) - 0.36f, Mathf.Abs(p.x - 0.12f) - 0.56f);
                return Mathf.Min(cloth, Stroke(p, -0.56f, 0.74f, -0.56f, -0.78f, 0.065f));
            }
            case Icon.Watch:
                return Any(Mathf.Abs(Circle(p, 0, -0.1f, 0.58f)) - 0.075f, Stroke(p, 0, -0.1f, 0.2f, 0.18f, 0.06f), Box(p, 0, 0.66f, 0.17f, 0.07f), Stroke(p, 0.5f, 0.52f, 0.58f, 0.44f, 0.06f));
            case Icon.Book:
            {
                var page = Any(Mathf.Abs(Box(p, -0.36f, 0, 0.34f, 0.52f)) - 0.055f, Mathf.Abs(Box(p, 0.36f, 0, 0.34f, 0.52f)) - 0.055f);
                return Any(page, Stroke(p, -0.50f, 0.2f, -0.22f, 0.2f, 0.04f), Stroke(p, -0.50f, 0, -0.22f, 0, 0.04f), Stroke(p, 0.50f, 0.2f, 0.22f, 0.2f, 0.04f), Stroke(p, 0.50f, 0, 0.22f, 0, 0.04f));
            }
            case Icon.Gear:
            {
                var a = Mathf.Repeat(Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2) * 8 + 0.5f, 1) - 0.5f;
                var tooth = Mathf.SmoothStep(0.76f, 0.56f, Mathf.InverseLerp(0.20f, 0.30f, Mathf.Abs(a)));
                return Cut(p.magnitude - tooth, p.magnitude - 0.27f);
            }
            case Icon.Exit:
            {
                var door = Cut(Mathf.Abs(Box(p, -0.2f, 0, 0.48f, 0.66f)) - 0.065f, Box(p, 0.3f, 0, 0.16f, 0.28f));
                return Any(door, Stroke(p, -0.1f, 0, 0.74f, 0, 0.065f), Stroke(p, 0.50f, 0.24f, 0.74f, 0, 0.065f), Stroke(p, 0.50f, -0.24f, 0.74f, 0, 0.065f));
            }
            case Icon.Back:
                return Any(Stroke(p, -0.66f, 0, 0.7f, 0, 0.07f), Stroke(p, -0.66f, 0, -0.22f, 0.42f, 0.07f), Stroke(p, -0.66f, 0, -0.22f, -0.42f, 0.07f));
            case Icon.Speaker:
                return Any(Box(p, -0.62f, 0, 0.17f, 0.21f), Triangle(p, new(-0.70f, 0), new(-0.10f, -0.56f), new(-0.10f, 0.56f)), Wave(p, 0.36f), Wave(p, 0.62f));
            case Icon.Camera:
                return Cut(Any(Box(p, 0, -0.08f, 0.74f, 0.46f, 0.1f), Box(p, 0, 0.42f, 0.27f, 0.14f, 0.06f)), Mathf.Abs(Circle(p, 0, -0.08f, 0.27f)) - 0.06f);
            case Icon.Play: return Triangle(p, new(-0.42f, 0.6f), new(-0.42f, -0.6f), new(0.62f, 0));
            case Icon.Retry:
            {
                var a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                var arc = Mathf.Max(Mathf.Abs(p.magnitude - 0.54f) - 0.075f, a is > 20 and < 75 ? 0.05f : -1);
                return Mathf.Min(arc, Triangle(p, new(0.24f, 0.24f), new(0.84f, 0.18f), new(0.60f, 0.66f)));
            }
            case Icon.Close: return Mathf.Min(Stroke(p, -0.5f, -0.5f, 0.5f, 0.5f, 0.065f), Stroke(p, -0.5f, 0.5f, 0.5f, -0.5f, 0.065f));
            case Icon.Bolt: return Mathf.Min(Triangle(p, new(0.18f, 0.80f), new(-0.46f, -0.08f), new(0.10f, -0.02f)), Triangle(p, new(-0.18f, -0.80f), new(0.46f, 0.08f), new(-0.10f, 0.02f)));
            default:
            {
                var a = Mathf.Repeat(Mathf.Atan2(p.x, p.y) / (Mathf.PI * 2) * 5 + 0.5f, 1) - 0.5f;
                return p.magnitude - Mathf.Lerp(0.78f, 0.34f, Mathf.Abs(a) * 2);
            }
        }
    }
}
