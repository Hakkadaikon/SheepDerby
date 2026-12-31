using System;
using System.IO;
using UnityEngine;

namespace SheepDerby.Editor.Farm;

/// <summary>牧場の写真1枚。座標は左上を原点にした画素で、切り出しや、斜めに写った面の引き直しに使う。</summary>
public sealed class Photo
{
    readonly Color[] px;
    public int Width { get; }
    public int Height { get; }

    public Photo(string file)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
        if (!t.LoadImage(File.ReadAllBytes("ModelSource/Photos/" + file))) throw new InvalidDataException(file);
        (Width, Height, px) = (t.width, t.height, t.GetPixels());
        UnityEngine.Object.DestroyImmediate(t);
    }

    public Color At(float x, float y)
    {
        x = Mathf.Clamp(x, 0, Width - 1.001f);
        y = Mathf.Clamp(Height - 1 - y, 0, Height - 1.001f);
        int i = (int)x, j = (int)y;
        float s = x - i, t = y - j;
        return Color.Lerp(Color.Lerp(px[j * Width + i], px[j * Width + i + 1], s), Color.Lerp(px[(j + 1) * Width + i], px[(j + 1) * Width + i + 1], s), t);
    }

    /// <summary>4つの角（左上から右回り）に囲まれた面の色。u は右、v は上へ 0〜1。</summary>
    public Color Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float u, float v)
    {
        var p = Vector2.Lerp(Vector2.Lerp(d, c, u), Vector2.Lerp(a, b, u), v);
        return At(p.x, p.y);
    }

    /// <summary>水平な地面を真上から見た色。side と depth は撮った人からの m。</summary>
    public Color Ground(float horizon, float side, float depth)
    {
        const float focal = 1406, eye = 1.6f; // 横の画角 65 度、目の高さ
        return At(Width * 0.5f + side * focal / depth, horizon + focal * eye / depth);
    }

    /// <summary>周りの明るさのむらを取り、継ぎ目なく繰り返せる絵にする。</summary>
    public static Color[] Seamless(int size, Func<float, float, Color> source, float border = 0.22f)
    {
        var raw = new Color[size * size];
        for (var y = 0; y < size; y++) for (var x = 0; x < size; x++) raw[y * size + x] = source((x + 0.5f) / size, (y + 0.5f) / size);
        // 大きなむらを平らにする
        const int coarse = 12;
        var mean = Color.black;
        var blocks = new Color[coarse * coarse];
        for (var y = 0; y < size; y++) for (var x = 0; x < size; x++) { var c = raw[y * size + x]; mean += c; blocks[y * coarse / size * coarse + x * coarse / size] += c; }
        mean /= size * size;
        for (var i = 0; i < blocks.Length; i++) blocks[i] /= size * size / (float)(coarse * coarse);
        Color Block(float u, float v)
        {
            float x = Mathf.Clamp(u * coarse - 0.5f, 0, coarse - 1.001f), y = Mathf.Clamp(v * coarse - 0.5f, 0, coarse - 1.001f);
            int i = (int)x, j = (int)y;
            return Color.Lerp(Color.Lerp(blocks[j * coarse + i], blocks[j * coarse + i + 1], x - i), Color.Lerp(blocks[(j + 1) * coarse + i], blocks[(j + 1) * coarse + i + 1], x - i), y - j);
        }
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var b = Block(x / (float)size, y / (float)size);
                raw[y * size + x] += (mean - b) * 0.85f;
            }
        // 端の帯を、反対側の外の絵と重ねる
        var edge = (int)(size * border);
        var inner = size - edge;
        var result = new Color[inner * inner];
        for (var y = 0; y < inner; y++)
            for (var x = 0; x < inner; x++)
            {
                float a = x < edge ? Mathf.SmoothStep(0, 1, x / (float)edge) : 1, b = y < edge ? Mathf.SmoothStep(0, 1, y / (float)edge) : 1;
                Color P(int i, int j) => raw[j * size + i];
                var near = a < 1 ? Color.Lerp(P(x + inner, y), P(x, y), a) : P(x, y);
                if (b < 1) near = Color.Lerp(a < 1 ? Color.Lerp(P(x + inner, y + inner), P(x, y + inner), a) : P(x, y + inner), near, b);
                near.a = 1;
                result[y * inner + x] = near;
            }
        return result;
    }
}
