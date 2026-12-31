using System;
using System.IO;
using SheepDerby.Editor.Sheep;
using SheepDerby.View.Farm;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor.Farm;

/// <summary>動く物と、取ると消える物。原点は地面、+Z が進む向き。</summary>
public static class PropBuilder
{
    const string Folder = AssetUtil.Root + "/Farm/Props";
    public const string CatalogPath = AssetUtil.Root + "/Farm/FarmCatalog.asset";

    public static FarmCatalog Build(FarmMaterials m)
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var store = new MeshStore("Props");
        GameObject Make(string name, Action<MeshBatch> draw, Action<Transform> more = null)
        {
            var b = new MeshBatch();
            draw(b);
            var go = b.ToObject(name, null, store.Save);
            more?.Invoke(go.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Folder}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }
        // 部品だけを別に回せるように、子として足す
        void Child(Transform parent, string name, Vector3 at, Action<MeshBatch> draw)
        {
            var b = new MeshBatch();
            draw(b);
            var go = b.ToObject(parent.name + name, parent, store.Save);
            go.name = name;
            go.transform.localPosition = at;
        }

        var catalog = ScriptableObject.CreateInstance<FarmCatalog>();
        catalog.box = Make("Box", b => Box(b, m));
        catalog.bale = Make("Bale", b =>
        {
            Buildings.Bale(b, m, new(-0.05f, 0.40f, 0), new(1.5f, 0.8f, 1.0f), 1);
            b.At(new(0.10f, 0.78f, 0), 24, () => Buildings.Bale(b, m, new(0, 0.34f, 0), new(1.2f, 0.68f, 0.85f), 2));
        });
        catalog.roll = Make("Roll", b => Buildings.Roll(b, m, Vector3.zero, 0.72f, 1.7f));
        catalog.bigRoll = Make("BigRoll", b => Buildings.Roll(b, m, Vector3.zero, 1.6f, 2.3f));
        catalog.tractor = Make("Tractor", b => Tractor(b, m), t =>
        {
            foreach (var x in (ReadOnlySpan<float>)[-1f, 1f])
            {
                Child(t, x < 0 ? "RearL" : "RearR", new(x * 0.98f, 0.92f, -0.75f), b => Wheel(b, m, 0.92f, 0.48f));
                Child(t, x < 0 ? "FrontL" : "FrontR", new(x * 0.80f, 0.52f, 1.35f), b => Wheel(b, m, 0.52f, 0.28f));
            }
        });
        catalog.clippers = Make("Clippers", b => Clippers(b, m));
        catalog.hay = Make("Hay", b => Buildings.Bale(b, m, Vector3.zero, new(0.62f, 0.36f, 0.40f), 7));
        catalog.bell = Make("Bell", b => Bell(b, m));
        catalog.fleece = Make("Fleece", b => Fleece(b, m));
        catalog.dog = DogBuilder.Build();
        return AssetUtil.Save(catalog, "Farm/FarmCatalog.asset");
    }

    /// <summary>「？」の木箱。原点は箱の真ん中。</summary>
    static void Box(MeshBatch b, FarmMaterials m)
    {
        const float r = 0.56f;
        var (panel, frame, mark) = (m.Gloss(0xF2B321), m.Gloss(0xFFF3D0), m.Gloss(0xD62A22));
        b.Box(panel, default, Vector3.one * (r * 2 - 0.08f));
        foreach (var x in (ReadOnlySpan<float>)[-1f, 1f])
            foreach (var y in (ReadOnlySpan<float>)[-1f, 1f])
            {
                b.Box(frame, new(x * r * 0.93f, y * r * 0.93f, 0), new(0.14f, 0.14f, r * 2));
                b.Box(frame, new(x * r * 0.93f, 0, y * r * 0.93f), new(0.14f, r * 2, 0.14f));
                b.Box(frame, new(0, x * r * 0.93f, y * r * 0.93f), new(r * 2, 0.14f, 0.14f));
            }
        for (var k = 0; k < 4; k++)
            b.At(default, k * 90, () =>
            {
                // 丸みのある「？」を短い棒で描く
                const float z = r - 0.02f;
                Vector3 before = default;
                for (var i = 0; i <= 12; i++)
                {
                    var a = Mathf.Lerp(190, -70, i / 12f) * Mathf.Deg2Rad;
                    var p = new Vector3(-Mathf.Cos(a) * 0.185f, 0.13f + Mathf.Sin(a) * 0.185f, z);
                    if (i > 0) b.Bar(mark, before, p, 0.06f, 0.11f);
                    before = p;
                }
                b.Bar(mark, before, new(0, -0.17f, z), 0.06f, 0.11f);
                b.Box(mark, new(0, -0.30f, z), new(0.12f, 0.12f, 0.06f));
            });
    }

    static void Wheel(MeshBatch b, FarmMaterials m, float r, float w)
    {
        var (tire, hub) = (m.Matte(0x191A1B), m.Gloss(0xE8B62A));
        b.Rod(tire, Vector3.left * w / 2, Vector3.right * w / 2, r * 0.92f, 26);
        for (var i = 0; i < 20; i++)
            foreach (var x in (ReadOnlySpan<float>)[-1f, 1f])
                b.At(Matrix4x4.Rotate(Quaternion.Euler(i * 18 + (x > 0 ? 9 : 0), 0, 0)), () => b.Bar(tire, new(0, r * 0.95f, -0.04f), new(x * w * 0.5f, r * 0.95f, 0.06f), 0.09f, r * 0.10f));
        foreach (var x in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Rod(hub, new(x * w * 0.42f, 0, 0), new(x * w * 0.53f, 0, 0), r * 0.56f, 22);
            b.Rod(m.Matte(0x6B5418), new(x * w * 0.5f, 0, 0), new(x * w * 0.60f, 0, 0), r * 0.17f, 12);
        }
    }

    static void Tractor(MeshBatch b, FarmMaterials m)
    {
        var (paint, dark, glass) = (m.Gloss(0x2F7A34), m.Matte(0x202224), m.Gloss(0x37505A));
        b.Box(dark, new(0, 0.80f, 0.35f), new(0.62f, 0.44f, 2.9f));
        b.Box(paint, new(0, 1.30f, 1.05f), new(0.84f, 0.72f, 1.75f));
        b.Box(m.Matte(0x17191A), new(0, 1.26f, 1.94f), new(0.66f, 0.56f, 0.04f));
        foreach (var x in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Rod(m.Gloss(0xFFF4D0), new(x * 0.28f, 1.52f, 1.93f), new(x * 0.28f, 1.52f, 1.99f), 0.09f, 14);
            b.Box(m.Gloss(0xF0C22C), new(x * 0.425f, 1.36f, 1.05f), new(0.02f, 0.10f, 1.6f));
            // 後輪の泥よけ
            for (var i = 0; i < 7; i++)
            {
                float a = (20 + i * 22) * Mathf.Deg2Rad, c = (42 + i * 22) * Mathf.Deg2Rad;
                b.Bar(paint, new(x * 0.98f, 0.92f + Mathf.Sin(a) * 1.02f, -0.75f + Mathf.Cos(a) * 1.02f), new(x * 0.98f, 0.92f + Mathf.Sin(c) * 1.02f, -0.75f + Mathf.Cos(c) * 1.02f), 0.54f, 0.05f);
            }
            // 屋根の柱
            foreach (var z in (ReadOnlySpan<float>)[0.15f, -1.35f]) b.Bar(dark, new(x * 0.62f, 1.2f, z), new(x * 0.58f, 2.55f, z * 0.9f), 0.07f, 0.07f);
        }
        b.Box(paint, new(0, 2.60f, -0.58f), new(1.44f, 0.12f, 1.75f));
        b.Box(glass, new(0, 2.05f, 0.13f), new(1.12f, 0.80f, 0.02f));
        b.Box(dark, new(0, 1.30f, -0.95f), new(0.62f, 0.14f, 0.55f));
        b.Box(dark, new(0, 1.62f, -1.22f), new(0.62f, 0.62f, 0.12f));
        b.Rod(dark, new(0, 1.45f, 0.10f), new(0, 1.62f, -0.18f), 0.035f);
        b.At(Matrix4x4.TRS(new(0, 1.63f, -0.20f), Quaternion.Euler(0, 90, -58), Vector3.one), () => b.Ring4(dark, default, 0.20f, 0.025f));
        b.Rod(m.Metal(0x55595C), new(0.26f, 1.6f, 1.45f), new(0.26f, 2.45f, 1.45f), 0.05f, 10);
        b.Bar(dark, new(-0.8f, 0.52f, 1.35f), new(0.8f, 0.52f, 1.35f), 0.10f, 0.12f);
        // 後ろに立てた「低速車」の三角
        b.Quad(m.Gloss(0xF06A1E), new(0.34f, 1.62f, -1.40f), new(0, 2.20f, -1.40f), new(0, 2.20f, -1.40f), new(-0.34f, 1.62f, -1.40f));
        b.Quad(m.Gloss(0xF06A1E), new(-0.34f, 1.62f, -1.40f), new(0, 2.20f, -1.40f), new(0, 2.20f, -1.40f), new(0.34f, 1.62f, -1.40f));
    }

    /// <summary>電気バリカン。刃が +Z。</summary>
    static void Clippers(MeshBatch b, FarmMaterials m)
    {
        var (body, dark, steel) = (m.Gloss(0xC92A20), m.Matte(0x1D1E20), m.Metal(0xD9DEE2));
        b.Rod(body, new(0, 0, -0.42f), new(0, 0.02f, 0.10f), 0.085f, 18, 0.115f);
        b.Rod(dark, new(0, 0, -0.50f), new(0, 0, -0.41f), 0.055f, 14, 0.085f);
        for (var i = 0; i < 5; i++) b.Ring(dark, new(0, 0, -0.34f + i * 0.05f), 0.090f + i * 0.0028f, 0.008f, 0.010f, 20, 4);
        b.Box(steel, new(0, 0.015f, 0.16f), new(0.26f, 0.10f, 0.14f));
        for (var i = 0; i < 9; i++)
        {
            var x = (i - 4) * 0.032f;
            b.Bar(steel, new(x, 0.00f, 0.22f), new(x, -0.012f, 0.42f), 0.013f, 0.022f);
            if (i < 8) b.Bar(m.Metal(0xAEB5BA), new(x + 0.016f, 0.030f, 0.22f), new(x + 0.016f, 0.018f, 0.36f), 0.015f, 0.018f);
        }
        b.Box(m.Gloss(0xF5E9C8), new(0, 0.118f, -0.08f), new(0.05f, 0.025f, 0.11f));
    }

    static void Bell(MeshBatch b, FarmMaterials m)
    {
        var (gold, inside) = (m.Metal(0xE0A83A), m.Matte(0x5A3C16));
        b.Rod(gold, new(0, 0.30f, 0), new(0, 0.18f, 0), 0.05f, 24, 0.16f);
        b.Rod(gold, new(0, 0.18f, 0), new(0, -0.18f, 0), 0.16f, 24, 0.24f, caps: false);
        b.Rod(gold, new(0, -0.18f, 0), new(0, -0.24f, 0), 0.24f, 24, 0.28f, caps: false);
        b.Disc(inside, new(0, -0.20f, 0), Vector3.down, 0.25f, 24);
        b.Bag(inside, new(0, -0.27f, 0), Vector3.one * 0.13f, 0, 1);
        b.At(Matrix4x4.TRS(new(0, 0.36f, 0), Quaternion.Euler(0, 90, 0), Vector3.one), () => b.Ring(gold, default, 0.075f, 0.022f, 0.03f, 20, 6));
        b.Rod(m.Gloss(0xB3202C), new(0, 0.10f, 0), new(0, 0.05f, 0), 0.190f, 24, 0.196f, caps: false);
    }

    /// <summary>黄金の毛のかたまり。</summary>
    static void Fleece(MeshBatch b, FarmMaterials m)
    {
        var gold = m.Metal(0xFFC93A);
        var random = new System.Random(4);
        for (var i = 0; i < 26; i++)
        {
            float y = 1 - (i + 0.5f) * 2 / 26, a = i * 2.39996f, r = Mathf.Sqrt(1 - y * y);
            b.Bag(gold, new Vector3(Mathf.Cos(a) * r * 0.24f, y * 0.17f, Mathf.Sin(a) * r * 0.20f), Vector3.one * (0.17f + (float)random.NextDouble() * 0.05f), 0, i);
        }
    }
}
