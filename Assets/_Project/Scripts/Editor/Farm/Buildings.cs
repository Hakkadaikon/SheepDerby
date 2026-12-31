using System;
using UnityEngine;
using Face = SheepDerby.Editor.Farm.MeshBatch.Face;

namespace SheepDerby.Editor.Farm;

/// <summary>写真に写っている建物を、形にする。原点は床の真ん中、+Z が正面。</summary>
public static class Buildings
{
    /// <summary>円すい屋根の金属サイロ。</summary>
    public static void Silo(MeshBatch b, FarmMaterials m, float radius, float height)
    {
        var tin = m.Sheet(3);
        b.Rod(tin, Vector3.zero, Vector3.up * height, radius, 28, caps: false);
        b.Rod(tin, Vector3.up * height, Vector3.up * (height + radius * 0.55f), radius * 1.04f, 28, radius * 0.10f);
        b.Rod(m.Metal(0xA9AFB4), Vector3.up * (height + radius * 0.5f), Vector3.up * (height + radius * 0.72f), radius * 0.13f, 12);
        for (var y = 1.4f; y < height; y += 1.4f) b.Ring4(m.Metal(0x8E959B), Vector3.up * y, radius + 0.03f, 0.05f);
        // はしご
        foreach (var x in (ReadOnlySpan<float>)[-0.25f, 0.25f]) b.Bar(m.Metal(0x6E757B), new(x, 0, radius + 0.12f), new(x, height, radius + 0.12f), 0.05f, 0.05f);
        for (var y = 0.4f; y < height; y += 0.4f) b.Bar(m.Metal(0x6E757B), new(-0.25f, y, radius + 0.12f), new(0.25f, y, radius + 0.12f), 0.035f, 0.035f);
    }

    /// <summary>サイロをまとめる塔と、穀物を送る管。</summary>
    public static void Tower(MeshBatch b, FarmMaterials m, float height, ReadOnlySpan<Vector3> to)
    {
        var steel = m.Metal(0x9BA2A8);
        const float w = 1.1f;
        foreach (var (x, z) in (ReadOnlySpan<(float, float)>)[(-1, -1), (1, -1), (-1, 1), (1, 1)]) b.Bar(steel, new(x * w, 0, z * w), new(x * w * 0.8f, height, z * w * 0.8f), 0.14f, 0.14f);
        for (var y = 0f; y < height - 1; y += 2)
            for (var k = 0; k < 4; k++)
            {
                var turn = Quaternion.Euler(0, k * 90, 0);
                b.Bar(steel, turn * new Vector3(-w, y, w), turn * new Vector3(w, y + 2, w) * 0.98f, 0.08f, 0.08f);
                b.Bar(steel, turn * new Vector3(-w, y, w), turn * new Vector3(w, y, w), 0.08f, 0.08f);
            }
        b.Box(m.Sheet(), new(0, height + 0.8f, 0), new(2.4f, 1.8f, 2.4f));
        foreach (var x in to) b.Rod(steel, new(0, height, 0), x, 0.17f, 8);
    }

    /// <summary>切妻屋根の、波板の倉庫。</summary>
    public static void Shed(MeshBatch b, FarmMaterials m, Vector3 size, int roof = 0x8D9296)
    {
        var (w, h, d) = (size.x / 2, size.y, size.z / 2);
        var tin = m.Sheet();
        var peak = h + w * 0.42f;
        b.Box(tin, new(0, h / 2, 0), new(size.x, h, size.z), Face.Sides);
        foreach (var z in (ReadOnlySpan<float>)[1f, -1f]) Triangle(b, tin, new(-w, h, d * z), new(0, peak, d * z), new(w, h, d * z), z);
        foreach (var x in (ReadOnlySpan<float>)[1f, -1f]) Slope(b, m.Sheet(), new(x * (w + 0.5f), h - 0.2f, d + 0.5f), new(0, peak + 0.05f, d + 0.5f), size.z + 1);
        // 正面の大きな引き戸と、暗い中
        b.Box(m.Matte(0x1B1D1F), new(-w * 0.35f, h * 0.36f, d + 0.02f), new(w * 0.75f, h * 0.72f, 0.05f));
        b.Box(m.Sheet(), new(w * 0.36f, h * 0.38f, d + 0.10f), new(w * 0.62f, h * 0.76f, 0.08f));
        b.Bar(m.Metal(roof), new(-w * 0.8f, h * 0.77f, d + 0.12f), new(w * 0.75f, h * 0.77f, d + 0.12f), 0.08f, 0.1f);
    }

    static void Triangle(MeshBatch b, in Paint paint, Vector3 left, Vector3 top, Vector3 right, float z)
    {
        if (z > 0) b.Quad(paint, right, top, top, left); else b.Quad(paint, left, top, top, right);
    }

    /// <summary>軒から棟への屋根1面。奥行きは -Z へ depth。</summary>
    static void Slope(MeshBatch b, in Paint paint, Vector3 eave, Vector3 ridge, float depth)
    {
        var back = Vector3.back * depth;
        if (eave.x > 0) { b.Quad(paint, eave, ridge, ridge + back, eave + back); b.Quad(paint, eave + back, ridge + back, ridge, eave); }
        else { b.Quad(paint, eave + back, ridge + back, ridge, eave); b.Quad(paint, eave, ridge, ridge + back, eave + back); }
    }

    /// <summary>二段に折れた屋根の赤い納屋。</summary>
    public static void Barn(MeshBatch b, FarmMaterials m, float width, float length, Paint wall, Paint roof)
    {
        var (w, d, h) = (width / 2, length / 2, width * 0.42f);
        Vector2 a = new(w + 0.4f, h - 0.15f), k = new(w * 0.62f, h + w * 0.62f), t = new(0, h + w * 0.95f);
        b.Box(wall, new(0, h / 2, 0), new(width, h, length), Face.Sides);
        foreach (var z in (ReadOnlySpan<float>)[1f, -1f])
        {
            // 妻側の壁
            Vector3 P(float x, float y) => new(x, y, d * z);
            if (z > 0) { b.Quad(wall, P(w, h), P(k.x, k.y), P(-k.x, k.y), P(-w, h)); b.Quad(wall, P(k.x, k.y), P(0, t.y), P(0, t.y), P(-k.x, k.y)); }
            else { b.Quad(wall, P(-w, h), P(-k.x, k.y), P(k.x, k.y), P(w, h)); b.Quad(wall, P(-k.x, k.y), P(0, t.y), P(0, t.y), P(k.x, k.y)); }
        }
        foreach (var x in (ReadOnlySpan<float>)[1f, -1f])
        {
            Slope(b, roof, new(a.x * x, a.y, d + 0.6f), new(k.x * x, k.y + 0.05f, d + 0.6f), length + 1.2f);
            Slope(b, roof, new(k.x * x, k.y + 0.05f, d + 0.6f), new(0.0001f * x, t.y + 0.05f, d + 0.6f), length + 1.2f);
        }
        // 白い縁取りの大扉と、干し草を入れる窓
        var white = m.Matte(0xE6E0D4);
        var f = d + 0.05f;
        b.Box(white, new(0, h * 0.40f, f), new(w * 1.02f, h * 0.80f, 0.06f));
        b.Box(wall, new(0, h * 0.39f, f + 0.03f), new(w * 0.92f, h * 0.72f, 0.06f));
        b.Box(white, new(0, h * 0.39f, f + 0.07f), new(0.10f, h * 0.72f, 0.04f));
        foreach (var x in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Bar(white, new(x * 0.05f, h * 0.05f, f + 0.08f), new(x * w * 0.45f, h * 0.73f, f + 0.08f), 0.10f, 0.04f);
            b.Bar(white, new(x * w * 0.45f, h * 0.05f, f + 0.08f), new(x * 0.05f, h * 0.73f, f + 0.08f), 0.10f, 0.04f);
        }
        b.Box(white, new(0, h * 1.32f, f), new(w * 0.44f, w * 0.44f, 0.06f));
        b.Box(m.Matte(0x201A17), new(0, h * 1.32f, f + 0.03f), new(w * 0.34f, w * 0.34f, 0.06f));
        for (var z = -d + 1.6f; z < d - 1; z += 3)
            foreach (var x in (ReadOnlySpan<float>)[-1f, 1f]) { b.Box(white, new(x * (w + 0.02f), h * 0.55f, z), new(0.06f, 1.0f, 0.9f)); b.Box(m.Gloss(0x232B33), new(x * (w + 0.05f), h * 0.55f, z), new(0.06f, 0.8f, 0.7f)); }
        // 棟の換気塔
        b.Box(white, new(0, t.y + 0.55f, 0), new(1.2f, 1.1f, 1.2f), Face.Sides);
        b.Rod(roof, new(0, t.y + 1.1f, 0), new(0, t.y + 1.9f, 0), 1.0f, 4, 0.05f);
    }

    /// <summary>白い母屋。</summary>
    public static void House(MeshBatch b, FarmMaterials m)
    {
        var (wall, trim, roof, glass) = (m.Matte(0xD9D5C9), m.Matte(0xF1EEE5), m.Tinted("RoofGray", m.Tin, new(0.42f, 0.41f, 0.40f), 2.4f), m.Gloss(0x2A333B));
        b.Box(wall, new(0, 2.9f, 0), new(8, 5.8f, 7), Face.Sides);
        foreach (var z in (ReadOnlySpan<float>)[1f, -1f]) Triangle(b, wall, new(-4, 5.8f, 3.5f * z), new(0, 8.4f, 3.5f * z), new(4, 5.8f, 3.5f * z), z);
        foreach (var x in (ReadOnlySpan<float>)[1f, -1f]) Slope(b, roof, new(x * 4.5f, 5.5f, 4), new(x * 0.0001f, 8.5f, 4), 8);
        b.Box(m.Matte(0x7A4A3C), new(2.2f, 8.2f, -1), new(0.8f, 2, 0.8f));
        foreach (var y in (ReadOnlySpan<float>)[1.7f, 4.5f])
            foreach (var x in (ReadOnlySpan<float>)[-2.5f, 0, 2.5f])
            {
                if (x == 0 && y < 2) { b.Box(m.Matte(0x5B2D22), new(0, 1.1f, 3.53f), new(1.1f, 2.2f, 0.08f)); continue; }
                b.Box(trim, new(x, y, 3.52f), new(1.2f, 1.6f, 0.06f)); b.Box(glass, new(x, y, 3.55f), new(0.95f, 1.35f, 0.06f));
            }
        // 玄関の張り出し
        b.Box(m.Plank(), new(0, 0.2f, 4.7f), new(8.4f, 0.3f, 2.4f));
        b.Quad(roof, new(4.4f, 2.75f, 6.1f), new(4.4f, 3.4f, 3.4f), new(-4.4f, 3.4f, 3.4f), new(-4.4f, 2.75f, 6.1f));
        b.Box(m.Matte(0x8D8A82), new(0, 2.72f, 6.0f), new(8.8f, 0.16f, 0.1f));
        for (var x = -4f; x <= 4; x += 2) b.Bar(trim, new(x, 0.3f, 5.8f), new(x, 2.8f, 5.8f), 0.14f, 0.14f);
    }

    /// <summary>水をくみ上げる風車。</summary>
    public static void Windmill(MeshBatch b, FarmMaterials m)
    {
        var steel = m.Metal(0x8A9095);
        foreach (var (x, z) in (ReadOnlySpan<(float, float)>)[(-1, -1), (1, -1), (-1, 1), (1, 1)]) b.Bar(steel, new(x * 1.3f, 0, z * 1.3f), new(x * 0.15f, 10, z * 0.15f), 0.09f, 0.09f);
        for (var i = 1; i < 6; i++)
        {
            var w = Mathf.Lerp(1.3f, 0.15f, i / 6f);
            for (var k = 0; k < 4; k++) { var q = Quaternion.Euler(0, k * 90, 0); b.Bar(steel, q * new Vector3(-w, i * 1.66f, w), q * new Vector3(w, i * 1.66f, w), 0.05f, 0.05f); }
        }
        b.Rod(steel, new(0, 10, -0.5f), new(0, 10, 0.9f), 0.12f);
        for (var i = 0; i < 14; i++)
        {
            var q = Quaternion.Euler(0, 0, i * 360f / 14);
            b.At(Matrix4x4.TRS(new(0, 10, 0.9f), q * Quaternion.Euler(0, 24, 0), Vector3.one), () => b.Box(steel, new(0, 1.05f, 0), new(0.34f, 1.4f, 0.02f)));
        }
        b.Box(m.Gloss(0xB43A2A), new(0, 10, -1.7f), new(0.03f, 0.9f, 1.4f));
        b.Bar(steel, new(0, 10, -0.5f), new(0, 10, -1.2f), 0.05f, 0.05f);
    }

    /// <summary>幹と葉の板でできた木。</summary>
    public static void Tree(MeshBatch b, PlantBatch leaves, FarmMaterials m, Vector3 at, float height, System.Random random)
    {
        float R(float x, float y) => x + (float)random.NextDouble() * (y - x);
        var bark = m.Plank(true);
        var fork = at + new Vector3(R(-0.3f, 0.3f), height * 0.38f, R(-0.3f, 0.3f));
        b.Rod(bark, at + Vector3.down * 0.4f, fork, height * 0.040f, 8, height * 0.028f, caps: false);
        for (var k = 0; k < 5; k++)
        {
            var q = Quaternion.Euler(R(24, 55), k * 72 + R(-20, 20), 0);
            b.Rod(bark, fork, fork + q * Vector3.up * height * R(0.22f, 0.36f), height * 0.020f, 6, height * 0.006f, caps: false);
        }
        var crown = at + Vector3.up * height * 0.66f;
        var radius = height * 0.34f;
        for (var i = 0; i < 74; i++)
        {
            var d = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1));
            if (d.sqrMagnitude > 1) d.Normalize();
            d *= Mathf.Lerp(0.55f, 1, R(0, 1));
            var c = crown + Vector3.Scale(d, new(radius, radius * 0.86f, radius));
            var size = height * R(0.15f, 0.24f);
            var q = Quaternion.LookRotation(new(R(-1, 1), R(-0.5f, 0.5f), R(-1, 1)));
            Vector3 side = q * Vector3.right * size / 2, up = q * Vector3.up * size;
            var kind = random.Next(4);
            leaves.Card(c - side - up / 2, c + side - up / 2, up, new(kind % 2 * 0.5f, kind / 2 * 0.5f, 0.5f, 0.5f), (d + Vector3.up * 0.6f).normalized, Mathf.Lerp(0.52f, 1.12f, d.y * 0.5f + 0.5f), 0.6f, 0.92f, 0.5f);
        }
    }

    /// <summary>四角く固めた干し草。</summary>
    public static void Bale(MeshBatch b, FarmMaterials m, Vector3 center, Vector3 size, int seed)
    {
        b.Bag(m.Hay(), center, size * 1.06f, 0.10f, seed);
        foreach (var x in (ReadOnlySpan<float>)[-0.24f, 0.24f]) b.Box(m.Matte(0xC9402E), center + new Vector3(x * size.x, 0, 0), new(0.03f, size.y * 0.985f, size.z * 0.985f));
    }

    /// <summary>転がして運ぶ、丸い干し草。軸は X。</summary>
    public static void Roll(MeshBatch b, FarmMaterials m, Vector3 center, float radius, float width)
    {
        b.Rod(m.Hay(1.1f), center - Vector3.right * width / 2, center + Vector3.right * width / 2, radius, 26, caps: false);
        foreach (var x in (ReadOnlySpan<float>)[-1f, 1f])
            for (var r = radius; r > 0.08f; r -= radius * 0.16f)
                b.Disc(m.Hay(r * 0.7f + 0.2f), center + Vector3.right * (x * (width / 2 + (radius - r) * 0.10f)), Vector3.right * x, r, 26);
        foreach (var x in (ReadOnlySpan<float>)[-0.3f, 0, 0.3f]) b.Ring(m.Matte(0xE9E4D2), center + Vector3.right * (x * width), radius + 0.008f, 0.012f, 0.02f, 30, 4);
    }
}
