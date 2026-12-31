using SheepDerby.Model.Balance;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Courses;
using SheepDerby.View;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor.Ui;

/// <summary>画面とエフェクトが使うアセット。シーンを組み立てる所から Configure を呼ぶ。</summary>
public static class UiAssets
{
    public static void Configure(RaceEffects effects)
    {
        var atlas = AssetUtil.SaveTexture("EffectAtlas.png", 1024, 512, EffectAtlas, linear: true, clamp: true);
        var blend = new Material(Shader.Find("SheepDerby/EffectBlend"));
        blend.SetTexture("_BaseMap", atlas);
        effects.blend = AssetUtil.Save(blend, "EffectBlend.mat");
        effects.solid = AssetUtil.Save(new Material(Shader.Find("SheepDerby/EffectSolid")), "EffectSolid.mat");
        EditorUtility.SetDirty(effects);
    }

    public static void Configure(UiRoot ui)
    {
        var art = ScriptableObject.CreateInstance<UiArt>();
        art.items = new Texture2D[(int)ItemId.Dog + 1];
        for (var i = ItemId.Hay; i <= ItemId.Dog; i++) art.items[(int)i] = Studio.Icon(i);
        (art.riders, art.faces) = (new Texture2D[Roster.All.Length], new Texture2D[Roster.All.Length]);
        for (var i = 0; i < Roster.All.Length; i++) (art.riders[i], art.faces[i]) = (Studio.Rider(i), Studio.Face(i));
        art.courses = new Texture2D[CourseCatalog.All.Length];
        for (var i = 0; i < art.courses.Length; i++) art.courses[i] = Studio.Course(i);
        (art.hero, art.title, art.menu) = (Studio.Hero, Photo("IMG_5250", new(0, 0.10f, 0.86f, 0.90f)), Photo("IMG_5247", new(0, 0.42f, 1, 0.58f), blur: true));
        ui.art = AssetUtil.Save(art, "UiArt.asset");
        var outlined = new Material(Shader.Find("TextMeshPro/Mobile/Distance Field"));
        outlined.EnableKeyword("OUTLINE_ON");
        ui.outlinedText = AssetUtil.Save(outlined, "TextOutline.mat");
        EditorUtility.SetDirty(ui);
    }

    /// <summary>牧場の写真の、使う範囲だけを切り出す。</summary>
    /// <param name="blur">ガラスの奥の景色として、ぼかす</param>
    static Texture2D Photo(string name, Rect part, bool blur = false)
    {
        var source = new Texture2D(2, 2);
        source.LoadImage(System.IO.File.ReadAllBytes($"ModelSource/Photos/{name}.jpg"));
        int w = (int)(source.width * part.width), h = (int)(source.height * part.height);
        var cut = new Texture2D(w, h, TextureFormat.RGB24, false);
        cut.SetPixels(source.GetPixels((int)(source.width * part.x), (int)(source.height * part.y), w, h));
        if (blur) cut = Blur(cut);
        AssetUtil.SaveTexture(name + ".png", cut, clamp: true);
        var path = $"{AssetUtil.Root}/{name}.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        (importer.npotScale, importer.mipmapEnabled, importer.maxTextureSize, importer.textureCompression) = (TextureImporterNPOTScale.None, false, 2048, TextureImporterCompression.CompressedHQ);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>小さく縮めてからならす。画面いっぱいに引き伸ばすと、なめらかなぼけになる。</summary>
    static Texture2D Blur(Texture2D source)
    {
        const int w = 384, reach = 5;
        var h = w * source.height / source.width;
        var from = new Color[w * h];
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) from[y * w + x] = Average(x, y);
        for (var pass = 0; pass < 4; pass++)
        {
            var (dx, dy) = pass % 2 == 0 ? (1, 0) : (0, 1);
            var to = new Color[from.Length];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var sum = Color.clear;
                    for (var k = -reach; k <= reach; k++) sum += from[Mathf.Clamp(y + dy * k, 0, h - 1) * w + Mathf.Clamp(x + dx * k, 0, w - 1)];
                    to[y * w + x] = sum / (reach * 2 + 1);
                }
            from = to;
        }
        var result = new Texture2D(w, h, TextureFormat.RGB24, false);
        result.SetPixels(from);
        return result;

        Color Average(int x, int y)
        {
            var sum = Color.clear;
            for (var k = 0; k < 16; k++) sum += source.GetPixelBilinear((x + (k % 4 + 0.5f) / 4) / w, (y + (k / 4 + 0.5f) / 4) / h);
            return sum / 16;
        }
    }

    /// <summary>
    /// エフェクトの絵。4×2マスで、赤が濃さや陰影、アルファが形。
    /// 下段: ぼかした丸、白一色、炎×2　上段: 砂埃×2、放射状の光、ちぎれた閃光
    /// </summary>
    static Color EffectAtlas(float u, float v)
    {
        var cell = Mathf.Min(3, (int)(u * 4)) + (v >= 0.5f ? 4 : 0);
        var (x, y) = (Mathf.Repeat(u * 4, 1) * 2 - 1, Mathf.Repeat(v * 2, 1) * 2 - 1);
        var r = Mathf.Sqrt(x * x + y * y);
        var rim = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.98f, 0.6f, r)); // マスの端では必ず消す
        var seed = 11.3f + cell * 17.7f;
        switch (cell)
        {
            case 0: return new(1, 1, 1, Mathf.SmoothStep(0, 1, 1 - r));
            case 1: return Color.white;
            case 2 or 3: // 炎。ゆがめたノイズで舌の形を作る
            {
                var (wx, wy) = (Cloud(x * 1.6f, y * 1.6f, seed) - 0.5f, Cloud(x * 1.6f, y * 1.6f, seed + 40) - 0.5f);
                var lick = 1 - Mathf.Abs(Cloud(x * 2.2f + wx * 2.6f, y * 2.2f + wy * 2.6f, seed + 80) * 2 - 1);
                return new(lick * lick, 0, 0, Mathf.Clamp01((1.12f - r) * (0.35f + 0.85f * lick)) * rim);
            }
            case 4 or 5: // 砂埃。もこもこした塊に上からの光を当てる
            {
                float Puff(float px, float py) => 1 - Mathf.Abs(Cloud(px * 1.7f, py * 1.7f, seed) * 2 - 1);
                var (here, lit) = (Puff(x, y), Puff(x - 0.05f, y + 0.09f));
                return new(Mathf.Clamp01(0.82f + (here - lit) * 1.5f + y * 0.1f), 0, 0, Mathf.Clamp01((1.05f - r) * (0.3f + 1.0f * here)) * rim);
            }
            default: // 光の筋と、とがった破裂
            {
                var (cx, cy) = r > 0.001f ? (x / r, y / r) : (1, 0);
                var spike = Mathf.PerlinNoise(cx * 5.5f + seed, cy * 5.5f + seed) * 0.6f + Mathf.PerlinNoise(cx * 13 + seed, cy * 13 + seed) * 0.4f;
                spike = Mathf.InverseLerp(0.34f, 0.72f, spike);
                if (cell == 6) return new(1, 1, 1, Mathf.Clamp01(Mathf.Pow(spike, 3) * (1 - r) * 1.3f + Mathf.Exp(-r * r * 26)) * rim);
                var body = Mathf.Clamp01((0.34f + spike * 0.62f - r) * 2.4f);
                return new(Cloud(x * 3, y * 3, seed), 0, 0, body * (0.72f + 0.28f * Cloud(x * 4, y * 4, seed + 9)) * rim);
            }
        }
    }

    static float Cloud(float x, float y, float seed)
    {
        var (sum, size, step) = (0f, 0.5f, 1f);
        for (var i = 0; i < 5; i++, size *= 0.5f, step *= 2.03f) sum += size * Mathf.PerlinNoise(x * step + seed + i * 7.1f, y * step + seed * 1.3f + i * 3.7f);
        return Mathf.Clamp01(sum / 0.97f);
    }
}
