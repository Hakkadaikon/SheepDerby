using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SheepDerby.Editor.Characters;

/// <summary>素材の絵。UV で読む。</summary>
public sealed class Picture
{
    readonly Color32[] pixels;
    readonly int width, height;

    Picture(Color32[] pixels, int width, int height) => (this.pixels, this.width, this.height) = (pixels, width, height);

    /// <summary>拡張子を付けずに渡す。無ければ null。</summary>
    public static Picture Load(string path)
    {
        var file = File.Exists(path + ".png") ? path + ".png" : path + ".jpg";
        if (!File.Exists(file)) return null;
        var texture = new Texture2D(2, 2);
        texture.LoadImage(File.ReadAllBytes(file));
        var picture = new Picture(texture.GetPixels32(), texture.width, texture.height);
        UnityEngine.Object.DestroyImmediate(texture);
        return picture;
    }

    public Color At(float u, float v)
    {
        float x = u * width - 0.5f, y = v * height - 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        return Color.Lerp(Color.Lerp(Pixel(x0, y0), Pixel(x0 + 1, y0), x - x0), Color.Lerp(Pixel(x0, y0 + 1), Pixel(x0 + 1, y0 + 1), x - x0), y - y0);
    }

    Color Pixel(int x, int y) => pixels[Math.Clamp(y, 0, height - 1) * width + Math.Clamp(x, 0, width - 1)];

    /// <summary>明るさの細かな差から、毛穴やしわの凹凸を作る。</summary>
    public Color[] Relief(int size, float strength)
    {
        var light = new float[size * size];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++) light[y * size + x] = Paint.Light(At((x + 0.5f) / size, (y + 0.5f) / size));
        // 大きな明暗（日焼けなど）は凹凸ではないので、周りの平均を引く
        var smooth = Blur(Blur(light, size, 1), size, size);
        var normal = new Color[size * size];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float H(int a, int b)
                {
                    var i = Math.Clamp(b, 0, size - 1) * size + Math.Clamp(a, 0, size - 1);
                    return Mathf.Clamp(light[i] - smooth[i], -0.12f, 0.12f);
                }
                var n = new Vector3((H(x - 1, y) - H(x + 1, y)) * strength, (H(x, y - 1) - H(x, y + 1)) * strength, 1).normalized;
                normal[y * size + x] = new(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
            }
        return normal;

        static float[] Blur(float[] from, int size, int step)
        {
            const int r = 10;
            var to = new float[from.Length];
            var other = step == 1 ? size : 1;
            for (var line = 0; line < size; line++)
            {
                var sum = 0f;
                for (var i = -r; i <= r; i++) sum += from[line * other + Math.Clamp(i, 0, size - 1) * step];
                for (var i = 0; i < size; i++)
                {
                    to[line * other + i * step] = sum / (2 * r + 1);
                    sum += from[line * other + Math.Min(i + r + 1, size - 1) * step] - from[line * other + Math.Max(i - r, 0) * step];
                }
            }
            return to;
        }
    }
}

/// <summary>絵を塗る1点。</summary>
public readonly struct Spot
{
    public readonly int Index, Triangle;
    public readonly Vector2 Uv;
    public readonly Vector3 Position;
    public readonly float Inside;
    public Spot(int index, int triangle, Vector2 uv, Vector3 position, float inside) => (Index, Triangle, Uv, Position, Inside) = (index, triangle, uv, position, inside);
}

/// <summary>立体の表面の位置を見ながら、UV の上に絵を塗る。</summary>
public static class Paint
{
    public static float Light(Color c) => c.r * 0.30f + c.g * 0.59f + c.b * 0.11f;

    /// <summary>同じ番号にはいつも同じ値を返す、粒の細かい乱れ（0〜1）。</summary>
    public static float Grain(int x, int y)
    {
        var h = (uint)(x * 374761393 + y * 668265263);
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    /// <summary>三角形が覆う点を1つずつ塗り、継ぎ目が出ないよう外へ少し広げる。</summary>
    public static Color[] Fill(List<Vtx[]> triangles, int size, Color empty, Func<Spot, Color> color)
    {
        var pixels = new Color[size * size];
        var filled = new bool[size * size];
        Each(triangles, size, s => (pixels[s.Index], filled[s.Index]) = (color(s), true));
        for (var pass = 0; pass < 6; pass++)
        {
            var before = (bool[])filled.Clone();
            for (var y = 1; y < size - 1; y++)
                for (var x = 1; x < size - 1; x++)
                {
                    var i = y * size + x;
                    if (before[i]) continue;
                    foreach (var o in (ReadOnlySpan<int>)[-1, 1, -size, size])
                        if (before[i + o]) { pixels[i] = pixels[i + o]; filled[i] = true; break; }
                }
        }
        for (var i = 0; i < pixels.Length; i++) if (!filled[i]) pixels[i] = empty;
        return pixels;
    }

    public static void Each(List<Vtx[]> triangles, int size, Action<Spot> visit)
    {
        for (var k = 0; k < triangles.Count; k++)
        {
            var t = triangles[k];
            Vector2 a = t[0].Uv * size, b = t[1].Uv * size, c = t[2].Uv * size;
            var det = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            if (Mathf.Abs(det) < 1e-6f) continue;
            int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - 1), x1 = Mathf.Min(size - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1);
            int y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - 1), y1 = Mathf.Min(size - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1);
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    float qx = x + 0.5f, qy = y + 0.5f;
                    var u = ((b.y - c.y) * (qx - c.x) + (c.x - b.x) * (qy - c.y)) / det;
                    var v = ((c.y - a.y) * (qx - c.x) + (a.x - c.x) * (qy - c.y)) / det;
                    var w = 1 - u - v;
                    if (u < -0.02f || v < -0.02f || w < -0.02f) continue;
                    visit(new(y * size + x, k, new(qx / size, qy / size), t[0].P * u + t[1].P * v + t[2].P * w, t[0].Inside * u + t[1].Inside * v + t[2].Inside * w));
                }
        }
    }

    public static Texture2D Save(string file, Color[] pixels, bool alpha = false, bool normal = false)
    {
        var size = (int)Mathf.Sqrt(pixels.Length);
        var texture = new Texture2D(size, size, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false, normal);
        texture.SetPixels(pixels);
        return AssetUtil.SaveTexture(file, texture, linear: normal, normal: normal, clamp: true);
    }
}
