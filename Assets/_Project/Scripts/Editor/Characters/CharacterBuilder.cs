using System;
using System.Collections.Generic;
using System.IO;
using SheepDerby.Model.Characters;
using SheepDerby.View.Characters;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor.Characters;

/// <summary>MakeHuman の CC0 素体から、着せ替えられるキャラクターの部品一式を作る。</summary>
public static class CharacterBuilder
{
    const string Folder = "Characters";
    public const string CatalogPath = AssetUtil.Root + "/" + Folder + "/CharacterCatalog.asset";

    [MenuItem("Tools/おっさん羊ダービー/キャラクターを再生成")]
    public static CharacterCatalog Build()
    {
        Directory.CreateDirectory($"{AssetUtil.Root}/{Folder}");
        AssetDatabase.Refresh();
        var bodies = new BodySet[Enum.GetValues(typeof(BodyType)).Length];
        Tailor reference = null;
        SourceHuman human = null;
        foreach (BodyType type in Enum.GetValues(typeof(BodyType)))
        {
            // (筋肉, 体重, 年齢)。体重を負にすると標準より細くなる
            var (muscle, weight, age) = type switch
            {
                BodyType.Slim => (0.30f, -0.10f, 0.42f),
                BodyType.Normal => (0.30f, 0.62f, 0.50f),
                BodyType.Heavy => (0.45f, 1.05f, 0.50f),
                _ => throw new ArgumentOutOfRangeException(),
            };
            var source = SourceHuman.Load(Path.GetFullPath("ModelSource/MPFB2"), Targets(muscle, weight, age));
            var tailor = new Tailor(source);
            bodies[(int)type] = BuildBody(type, source, tailor);
            if (type is BodyType.Normal) (reference, human) = (tailor, source);
        }
        var catalog = ScriptableObject.CreateInstance<CharacterCatalog>();
        catalog.bodies = bodies;
        BuildMaterials(catalog, human, reference);
        catalog = AssetUtil.Save(catalog, $"{Folder}/CharacterCatalog.asset");
        AssetDatabase.SaveAssets();
        return catalog;
    }

    static Dictionary<string, float> Targets(float muscle, float weight, float age)
    {
        var targets = new Dictionary<string, float> { ["asian-male-young"] = 1 - age, ["asian-male-old"] = age };
        foreach (var (ageName, a) in (ReadOnlySpan<(string, float)>)[("young", 1 - age), ("old", age)])
            foreach (var (muscleName, m) in (ReadOnlySpan<(string, float)>)[("averagemuscle", 1 - muscle), ("maxmuscle", muscle)])
                foreach (var (weightName, w) in (ReadOnlySpan<(string, float)>)[("averageweight", 1 - weight), ("maxweight", weight)])
                    targets[$"universal-male-{ageName}-{muscleName}-{weightName}"] = a * m * w;
        return targets;
    }

    static BodySet BuildBody(BodyType type, SourceHuman h, Tailor tailor)
    {
        Mesh Save(string part, List<Vtx[]> triangles) => AssetUtil.Save(Surface.ToMesh(part, [triangles], h.BoneHeads), $"{Folder}/{type}{part}.asset");
        Mesh Face(string part, List<Vtx[]> triangles) => AssetUtil.Save(Surface.ToMesh(part, [triangles], h.BoneHeads, h.JawHinge), $"{Folder}/{type}{part}.asset");
        List<Vtx[]> shirt = tailor.TShirt(), pants = tailor.Pants();
        var set = new BodySet
        {
            height = tailor.Height,
            boneNames = [.. h.BoneNames], boneParents = [.. h.BoneParents], boneHeads = [.. h.BoneHeads],
            // TopStyle の順: TShirt, LongCoat, Tank
            skins = [Face("SkinTShirt", tailor.Skin(0.62f, 0.528f, 0.082f)), Face("SkinLongCoat", tailor.Skin(1.90f, 0.44f, 0.095f)), Face("SkinTank", tailor.Skin(-1, 0.44f, 0.095f))],
            tops = [Save("TShirt", shirt), Save("LongCoat", tailor.LongCoat()), Save("Tank", tailor.Tank())],
            // HairStyle の順: Buzz, Short, Pompadour, Mohawk, Long, Barcode, Horseshoe
            hairs = [Save("HairBuzz", tailor.Buzz()), Save("HairShort", tailor.Short()), Save("HairPompadour", tailor.Pompadour()), Save("HairMohawk", tailor.Mohawk()), Save("HairLong", tailor.Long()), Save("HairBarcode", tailor.Barcode()), Save("HairHorseshoe", tailor.Horseshoe())],
            inner = Save("Inner", tailor.Inner()), eyes = Save("Eyes", tailor.Eyes()), teeth = Face("Teeth", tailor.Teeth()), tongue = Face("Tongue", tailor.Tongue()), brows = Save("Brows", tailor.Brows()), pants = Save("Pants", pants), shoes = Save("Shoes", tailor.Shoes()),
            apron = Save("Apron", tailor.Apron(shirt, pants)), sunglasses = Save("Sunglasses", tailor.Sunglasses()),
            glasses = Save("Glasses", tailor.Glasses()), mustache = Save("Mustache", tailor.Mustache()), headband = Save("Headband", tailor.Headband()), necktie = Save("Necktie", tailor.Necktie()),
        };
        var common = set.eyes.vertexCount + set.brows.vertexCount + set.pants.vertexCount + set.shoes.vertexCount;
        Debug.Log($"[SD] {type} height={set.height:F2} 共通={common} 肌={set.skins[0].vertexCount}/{set.skins[1].vertexCount}/{set.skins[2].vertexCount} 上着={set.tops[0].vertexCount}/{set.tops[1].vertexCount}/{set.tops[2].vertexCount} "
            + $"髪={string.Join("/", Array.ConvertAll(set.hairs, x => x.vertexCount))} 前掛け={set.apron.vertexCount}");
        return set;
    }

    // ---- 材質 ----

    static void BuildMaterials(CharacterCatalog catalog, SourceHuman h, Tailor tailor)
    {
        var weave = AssetUtil.NormalFromHeight($"{Folder}/ClothWeave_N.png", 256, 5, (u, v) =>
            AssetUtil.Tile(u, v, 5, 2) * 0.5f);
        var strands = AssetUtil.SaveTexture($"{Folder}/HairStrands.png", 256, 256, (u, v) =>
        {
            var s = Mathf.Lerp(0.62f, 1.0f, AssetUtil.Tile(u, v * 0.12f, 60, 5));
            return new Color(s, s, s);
        });
        var iris = AssetUtil.SaveTexture($"{Folder}/Eye.png", 256, 256, (u, v) =>
        {
            var r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2;
            var a = Mathf.Atan2(v - 0.5f, u - 0.5f);
            if (new Vector2(u - 0.56f, v - 0.57f).magnitude < 0.028f) return Color.white;
            if (r < 0.18f) return new Color(0.01f, 0.01f, 0.01f);
            if (r < 0.44f) return Color.Lerp(new Color(0.20f, 0.10f, 0.05f), new Color(0.06f, 0.03f, 0.02f), Mathf.InverseLerp(0.3f, 0.44f, r) + Mathf.PerlinNoise(a * 6 + 20, r * 4) * 0.35f);
            return Color.Lerp(new Color(0.92f, 0.90f, 0.88f), new Color(0.84f, 0.68f, 0.62f), Mathf.InverseLerp(0.6f, 1, r) * 0.6f);
        }, clamp: true);
        var sole = AssetUtil.SaveTexture($"{Folder}/Shoe.png", 16, 16, (_, v) => v < 0.45f ? new Color(0.86f, 0.85f, 0.82f) : Color.white, clamp: true);

        Material Make(string name, float smoothness, Texture2D map = null, Texture2D bump = null, float bumpScale = 1, bool doubleSided = false) =>
            AssetUtil.Lit($"{Folder}/{name}", Color.white, smoothness, map: map, bump: bump, bumpScale: bumpScale, emission: Color.black, doubleSided: doubleSided);
        catalog.skin = Make("Skin", 0.34f, BakeSkin(h, tailor));
        catalog.eye = Make("Eye", 0.85f, iris);
        catalog.mouth = Make("Mouth", 0.45f, doubleSided: true);
        catalog.cloth = Make("Cloth", 0.08f, bump: weave, bumpScale: 0.14f, doubleSided: true);
        catalog.apron = Make("Apron", 0.16f, bump: weave, bumpScale: 0.20f, doubleSided: true);
        catalog.hair = Make("Hair", 0.40f, strands, doubleSided: true);
        catalog.shoes = Make("Shoes", 0.35f, sole);
        catalog.glasses = Make("Glasses", 0.92f, doubleSided: true);
        // 布と髪は映り込みを切る。袖の内側などの裏面が、浅い角度の反射で白く飛ぶのを防ぐ
        foreach (var matte in (ReadOnlySpan<Material>)[catalog.cloth, catalog.apron, catalog.hair])
        {
            matte.SetFloat("_EnvironmentReflections", 0);
            matte.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(matte);
        }
    }

    static readonly Color MouthInside = new(0.30f, 0.09f, 0.09f);

    /// <summary>色むらを UV に焼き込む。UV は体型によらず同じなので1枚で足りる。</summary>
    static Texture2D BakeSkin(SourceHuman h, Tailor tailor)
    {
        const int size = 1024;
        var px = new Color[size * size];
        var filled = new bool[size * size];
        foreach (var t in h.Groups["body"])
        {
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
                    px[y * size + x] = Color.Lerp(tailor.SkinTone(t[0].P * u + t[1].P * v + t[2].P * w), MouthInside, t[0].Inside * u + t[1].Inside * v + t[2].Inside * w);
                    filled[y * size + x] = true;
                }
        }
        // UV の継ぎ目が出ないよう外側へ数ピクセル広げる
        for (var pass = 0; pass < 6; pass++)
        {
            var src = (bool[])filled.Clone();
            for (var y = 1; y < size - 1; y++)
                for (var x = 1; x < size - 1; x++)
                {
                    var i = y * size + x;
                    if (src[i]) continue;
                    foreach (var o in (ReadOnlySpan<int>)[-1, 1, -size, size])
                        if (src[i + o]) { px[i] = px[i + o]; filled[i] = true; break; }
                }
        }
        for (var i = 0; i < px.Length; i++) if (!filled[i]) px[i] = new Color(0.95f, 0.95f, 0.95f);
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.SetPixels(px);
        return AssetUtil.SaveTexture($"{Folder}/SkinTone.png", tex);
    }
}
