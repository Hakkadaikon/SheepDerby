using System;
using System.IO;
using SheepDerby.Model.Courses;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor.Farm;

/// <summary>写真から、空の一周と、土・草・麦・とうもろこしの素材を作る。</summary>
public static class FarmTextures
{
    public const string Folder = "Farm";

    /// <summary>コースごとの写真の読み方。</summary>
    /// <param name="Horizon">地平線の高さ（上からの画素）</param>
    /// <param name="CleanFrom">建物の写っていない範囲</param>
    readonly record struct Scene(string File, float Horizon, float CleanFrom, float CleanTo);

    static Scene Of(CourseId id) => id switch
    {
        CourseId.SiloFarm => new("IMG_5246.jpg", 322, 0, 1030),
        CourseId.GrainRoad => new("IMG_5248.jpg", 358, 60, 1330),
        _ => new("IMG_5249.jpg", 338, 860, 1792),
    };

    static Texture2D Save(string name, int size, Color[] px)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.SetPixels(px);
        return AssetUtil.SaveTexture($"{Folder}/{name}.png", t);
    }

    static Texture2D Tile(string name, int size, Func<float, float, Color> source)
    {
        var px = Photo.Seamless(size, source);
        return Save(name, (int)Mathf.Sqrt(px.Length), px);
    }

    /// <summary>土の道。1枚が約 3m 四方。</summary>
    public static Texture2D Dirt(CourseId id)
    {
        var photo = new Photo(Of(id).File);
        var h = Of(id).Horizon;
        return id switch
        {
            CourseId.SiloFarm => Tile("DirtSilo", 1024, (u, v) => photo.Ground(h, (u - 0.5f) * 3.4f - 0.2f, Mathf.Lerp(4.35f, 7.6f, v))),
            CourseId.GrainRoad => Tile("DirtGrain", 1024, (u, v) => photo.Ground(h, Mathf.Lerp(-1.55f, -0.42f, u), Mathf.Lerp(3.7f, 6.6f, v)) * 1.02f),
            _ => Tile("DirtBarn", 1024, (u, v) => photo.Ground(h, (u - 0.5f) * 2.3f + 0.1f, Mathf.Lerp(3.45f, 5.3f, v))),
        };
    }

    public static Texture2D Grass(CourseId id)
    {
        if (id is CourseId.BarnHill)
        {
            var dry = new Photo("IMG_5249.jpg");
            return Tile("GrassBarn", 768, (u, v) => Color.Lerp(dry.At(Mathf.Lerp(1330, 1640, u), Mathf.Lerp(470, 350, v)), dry.At(Mathf.Lerp(1480, 1780, u), Mathf.Lerp(980, 820, v)), 0.45f) * 1.12f);
        }
        var photo = new Photo("IMG_5250.jpg");
        return Tile("GrassGreen", 1024, (u, v) => photo.At(Mathf.Lerp(1090, 1760, u), Mathf.Lerp(770, 520, v)));
    }

    /// <summary>麦（左の写り）ととうもろこし（右の写り）。上の端は、穂先の形に切り抜く。</summary>
    public static Texture2D Crop(bool corn)
    {
        var photo = new Photo("IMG_5248.jpg");
        const int w = 1024, h = 512;
        var px = new Color[w * h];
        Color At(float u, float v) => corn
            ? photo.Quad(new(1300, 372), new(1790, 352), new(1790, 632), new(1300, 505), u, v)
            : photo.Quad(new(4, 382), new(470, 382), new(470, 596), new(4, 660), u, v);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                // 左右は折り返して継ぎ目を消す
                var c = At(1 - Mathf.Abs(u * 2 - 1), v);
                var stalk = Mathf.Max(AssetUtil.Tile(u, 0.3f, corn ? 90 : 150, 3), AssetUtil.Tile(u, 0.7f, corn ? 46 : 80, 9) * 0.98f);
                var tall = Mathf.Lerp(0.70f, 1.10f, Mathf.InverseLerp(0.40f, 0.72f, stalk));
                var a = Mathf.Clamp01((tall - v) * 26);
                // 根元は暗く落とす
                c *= Mathf.Lerp(0.55f, 1.08f, Mathf.SmoothStep(0, 1, v * 1.4f));
                c.a = a;
                px[y * w + x] = c;
            }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(px);
        return AssetUtil.SaveTexture($"{Folder}/{(corn ? "Corn" : "Wheat")}.png", t);
    }

    /// <summary>草の株。1枚に4株。</summary>
    public static Texture2D Tufts()
    {
        const int w = 512, h = 256;
        var px = new Color[w * h];
        for (var i = 0; i < px.Length; i++) px[i] = new Color(0.30f, 0.38f, 0.14f, 0);
        var random = new System.Random(5);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (var tuft = 0; tuft < 4; tuft++)
            for (var blade = 0; blade < 34; blade++)
            {
                float root = (tuft + 0.5f) * 128 + R(-26, 26), lean = R(-34, 34), tall = R(0.40f, 0.97f) * h, thick = R(2.2f, 4.4f);
                var tint = Color.Lerp(new(0.27f, 0.33f, 0.14f), new(0.66f, 0.64f, 0.36f), R(0, 1));
                for (var y = 0; y < tall; y++)
                {
                    var t = y / tall;
                    var x = Mathf.Clamp(root + lean * t * t, tuft * 128 + 4, tuft * 128 + 124);
                    var half = thick * (1 - t * t) + 0.4f;
                    for (var i = Mathf.Max(0, (int)(x - half)); i <= Mathf.Min(w - 1, (int)(x + half)); i++)
                    {
                        var c = tint * Mathf.Lerp(0.55f, 1.1f, t) * (i < x ? 0.9f : 1.05f);
                        c.a = 1;
                        px[y * w + i] = c;
                    }
                }
            }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        return AssetUtil.SaveTexture($"{Folder}/Tufts.png", tex, clamp: true);
    }

    /// <summary>葉の茂み。1枚に4種。</summary>
    public static Texture2D Leaves()
    {
        const int size = 512;
        var px = new Color[size * size];
        for (var i = 0; i < px.Length; i++) px[i] = new Color(0.20f, 0.28f, 0.10f, 0);
        var random = new System.Random(8);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (var cell = 0; cell < 4; cell++)
            for (var n = 0; n < 260; n++)
            {
                float a = R(0, Mathf.PI * 2), r = Mathf.Sqrt(R(0, 1)) * 108;
                float cx = cell % 2 * 256 + 128 + Mathf.Cos(a) * r, cy = cell / 2 * 256 + 128 + Mathf.Sin(a) * r, turn = R(0, Mathf.PI), len = R(9, 17), wide = len * 0.42f;
                var tint = Color.Lerp(new(0.17f, 0.22f, 0.09f), new(0.46f, 0.48f, 0.24f), R(0, 1) * 0.6f + Mathf.Clamp01(Mathf.Sin(a) * 0.5f + 0.5f) * 0.4f);
                for (var y = (int)(cy - len); y <= cy + len; y++)
                    for (var x = (int)(cx - len); x <= cx + len; x++)
                    {
                        if (x < cell % 2 * 256 || x >= cell % 2 * 256 + 256 || y < cell / 2 * 256 || y >= cell / 2 * 256 + 256) continue;
                        float dx = x - cx, dy = y - cy, p = dx * Mathf.Cos(turn) + dy * Mathf.Sin(turn), q = -dx * Mathf.Sin(turn) + dy * Mathf.Cos(turn);
                        if (p * p / (len * len) + q * q / (wide * wide) > 1) continue;
                        var c = tint * (Mathf.Abs(q) < 0.8f ? 1.25f : q > 0 ? 1.05f : 0.88f);
                        c.a = 1;
                        px[y * size + x] = c;
                    }
            }
        return Save("Leaves", size, px);
    }

    public static Texture2D Wood() => AssetUtil.SaveTexture($"{Folder}/Wood.png", 256, 256, static (u, v) =>
    {
        var grain = AssetUtil.Tile(u, v * 0.08f, 40, 3) * 0.6f + AssetUtil.Tile(u, v * 0.2f, 14, 7) * 0.4f;
        var crack = Mathf.SmoothStep(0.30f, 0.38f, AssetUtil.Tile(u, v * 0.1f, 22, 12));
        return Color.Lerp(new(0.44f, 0.39f, 0.33f), new(0.92f, 0.85f, 0.75f), grain) * Mathf.Lerp(0.55f, 1, crack);
    });

    /// <summary>波板。</summary>
    public static Texture2D Tin() => AssetUtil.SaveTexture($"{Folder}/Tin.png", 256, 256, static (u, v) =>
    {
        var wave = 0.74f + 0.16f * Mathf.Sin(u * Mathf.PI * 2 * 12);
        var seam = v % 0.25f < 0.012f ? 0.72f : 1;
        var stain = Mathf.Lerp(0.80f, 1.05f, AssetUtil.Tile(u * 0.5f, v * 0.25f, 12, 4));
        return new Color(0.96f, 0.98f, 1) * (wave * seam * stain);
    });

    public static Texture2D Straw() => AssetUtil.SaveTexture($"{Folder}/Straw.png", 512, 512, static (u, v) =>
    {
        var s = AssetUtil.Tile(u + AssetUtil.Tile(u, v, 5, 4) * 0.12f, v * 0.12f, 110, 3) * 0.6f + AssetUtil.Tile(u * 0.3f, v + AssetUtil.Tile(u, v, 6, 9) * 0.1f, 80, 6) * 0.4f;
        return Color.Lerp(new(0.42f, 0.31f, 0.12f), new(0.95f, 0.81f, 0.46f), Mathf.InverseLerp(0.28f, 0.66f, s));
    });

    // ---- 空 ----

    const int SkyWidth = 6144, SkyHeight = 1024;
    /// <summary>空の絵が覆う仰角（度）。</summary>
    public const float SkyLow = -6, SkyHigh = 60;

    /// <summary>
    /// 一周の空。0度の向きに写真をそのまま1枚置き、残りは建物の無い範囲を裏返しながら並べる。
    /// 写真より上は、空を上へ折り返し、天頂の色へなじませる。
    /// </summary>
    public static (Texture2D Sky, Color Haze, Color Zenith) Panorama(CourseId id)
    {
        var x = Of(id);
        var photo = new Photo(x.File);
        const float perDegree = 1792 / 65f;                  // 写真の横 1 度あたりの画素
        const float photoSpan = 65f, blend = 7f;             // 写真の幅と、重ねる幅（度）
        var top = x.Horizon / perDegree;                      // 写真の上の端の仰角
        Color haze = Average(photo, x.CleanFrom, x.CleanTo, x.Horizon - 26, x.Horizon - 8), high = Average(photo, x.CleanFrom, x.CleanTo, 0, 24);
        var zenith = Color.Lerp(high, new Color(high.r * 0.55f, high.g * 0.70f, high.b * 0.92f), id is CourseId.SiloFarm ? 0.55f : 0.85f);
        var ground = Average(photo, x.CleanFrom, x.CleanTo, x.Horizon + 24, x.Horizon + 60);

        Color Clean(float degree, float elevation)
        {
            // 建物の無い範囲を行ったり来たりする
            var span = x.CleanTo - x.CleanFrom - 8;
            return Sample(x.CleanFrom + 4 + Mathf.PingPong(degree * perDegree * 0.92f, span), elevation);
        }
        Color Sample(float px, float elevation)
        {
            var y = x.Horizon - elevation * perDegree;
            if (y < 0) y = Mathf.PingPong(-y, x.Horizon * 0.72f);
            return photo.At(px, y);
        }

        var pixels = new Color[SkyWidth * SkyHeight];
        for (var j = 0; j < SkyHeight; j++)
        {
            // 地平線の近くに画素を多く割り当てる（シェーダーと同じ式）
            var v = (j + 0.5f) / SkyHeight;
            var elevation = SkyLow + (SkyHigh - SkyLow) * v * v;
            for (var i = 0; i < SkyWidth; i++)
            {
                var degree = (i + 0.5f) / SkyWidth * 360 - 180;
                var c = Clean(degree + 400, elevation);
                var inside = photoSpan * 0.5f - Mathf.Abs(degree);
                if (inside > 0)
                {
                    var k = Mathf.SmoothStep(0, 1, inside / blend) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(top - 1.6f, top - 0.1f, elevation));
                    if (k > 0) c = Color.Lerp(c, photo.At(photo.Width * 0.5f + degree * perDegree, x.Horizon - elevation * perDegree), k);
                }
                // 上は天頂の色へ、下は草原の色へ
                c = Color.Lerp(c, zenith, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(top * 1.3f, 52, elevation)) * 0.96f);
                c = Color.Lerp(ground, c, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-3.2f, -0.9f, elevation)));
                c.a = 1;
                pixels[j * SkyWidth + i] = c;
            }
        }
        var t = new Texture2D(SkyWidth, SkyHeight, TextureFormat.RGB24, false);
        t.SetPixels(pixels);
        var saved = AssetUtil.SaveTexture($"{Folder}/Sky{id}.png", t);
        var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(saved));
        (importer.mipmapEnabled, importer.maxTextureSize, importer.textureCompression) = (false, 8192, TextureImporterCompression.CompressedHQ);
        (importer.npotScale, importer.wrapModeU, importer.wrapModeV) = (TextureImporterNPOTScale.None, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
        importer.SaveAndReimport();
        return (AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GetAssetPath(saved)), haze, zenith);
    }

    static Color Average(Photo photo, float x0, float x1, float y0, float y1)
    {
        var (sum, n) = (Color.black, 0);
        for (var y = y0; y <= y1; y += 3) for (var x = x0; x < x1; x += 9) { sum += photo.At(x, y); n++; }
        sum /= n;
        sum.a = 1;
        return sum;
    }
}
