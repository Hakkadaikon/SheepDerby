using System;
using System.Collections.Generic;
using SheepDerby.Model.Courses;
using SheepDerby.View.Farm;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace SheepDerby.Editor.Farm;

/// <summary>コース1つ分の景色を、コースの線と写真から組み立てる。</summary>
public sealed class CourseBuilder
{
    const string Shaders = "Assets/_Project/Scripts/View/Farm/";

    readonly Course course;
    readonly FarmMaterials m;
    readonly MeshStore store;
    readonly Terrain land;
    readonly Transform root;
    readonly Random random;
    readonly MeshBatch solid = new();
    readonly PlantBatch grass = new(45), leaves = new(90), wheat = new(60), corn = new(60);
    /// <summary>建物を置いた所。木や草を重ねない。</summary>
    readonly List<(Vector3 At, float Radius)> taken = [];

    CourseBuilder(Course course, FarmMaterials materials, Transform parent)
    {
        (this.course, m) = (course, materials);
        store = new($"Course{course.Id}");
        land = new(course);
        random = new(100 + (int)course.Id);
        root = new GameObject(course.Id.ToString()).transform;
        root.SetParent(parent, false);
    }

    public static CourseView Build(Course course, FarmMaterials materials, Transform parent) => new CourseBuilder(course, materials, parent).Run();

    float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
    static Vector3 U(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    Vector3 Along(float s, float side) => U(course.Center(s)) + U(course.Right(s)) * side;
    float Yaw(float s) => course.Yaw(s) * Mathf.Rad2Deg;
    float Fence(float s) => course.Half(s) + Terrain.Shoulder;

    CourseView Run()
    {
        var view = root.gameObject.AddComponent<CourseView>();
        Ground();
        Light(view);
        Patches();
        Ramps();
        Edges();
        Gate();
        Signs();
        Landmarks();
        Trees();
        Tufts();
        Watchers(view);
        solid.ToObject("Solid", root, store.Save).isStatic = true;
        grass.ToObjects("Grass", root, m.Grass, store, false);
        leaves.ToObjects("Leaves", root, m.Leaves, store, true);
        wheat.ToObjects("Wheat", root, m.Wheat, store, true);
        corn.ToObjects("Corn", root, m.Corn, store, true);
        Debug.Log($"[SD] {course.Name} 長さ={course.Length:F0}m 立体={solid.Triangles}面");
        return view;
    }

    // ---- 地面 ----

    GameObject Put(Mesh mesh, Material material, bool shadows = false)
    {
        var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(root, false);
        go.GetComponent<MeshFilter>().sharedMesh = store.Save(mesh);
        var r = go.GetComponent<MeshRenderer>();
        (r.sharedMaterial, r.shadowCastingMode) = (material, shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
        return go;
    }

    Material Make(string shader, string name) => AssetUtil.Save(new Material(AssetDatabase.LoadAssetAtPath<Shader>(Shaders + shader + ".shader")), $"Farm/{name}.mat");

    void Ground()
    {
        var ground = Make("Ground", "Ground" + course.Id);
        ground.SetTexture("_Dirt", FarmTextures.Dirt(course.Id));
        ground.SetTexture("_Grass", FarmTextures.Grass(course.Id));
        var (dirt, field) = course.Id switch
        {
            CourseId.SiloFarm => (new Color(1.12f, 1.06f, 1.0f), new Color(1.02f, 1.04f, 0.92f)),
            CourseId.GrainRoad => (new Color(1.12f, 1.06f, 0.98f), new Color(1.02f, 1.0f, 0.86f)),
            _ => (new Color(1.10f, 1.06f, 1.02f), new Color(1.10f, 1.10f, 0.86f)),
        };
        ground.SetColor("_DirtTint", dirt);
        ground.SetColor("_GrassTint", field);
        ground.SetFloat("_GrassSize", 4.5f);
        Put(land.Road(), ground);
        Put(land.Land(), ground);
    }

    void Light(CourseView view)
    {
        var (sky, haze, zenith) = FarmTextures.Panorama(course.Id);
        var material = Make("Sky", "Sky" + course.Id);
        material.SetTexture("_MainTex", sky);
        material.SetColor("_Zenith", zenith);
        view.sky = material;
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(root, false);
        (sun.type, sun.shadows) = (LightType.Directional, LightShadows.Soft);
        (Vector3 angle, Color color, float power, float shadow) = course.Id switch
        {
            CourseId.SiloFarm => (new Vector3(48, -40, 0), new Color(1, 0.975f, 0.94f), 1.55f, 0.72f), // 薄曇り
            CourseId.GrainRoad => (new Vector3(44, 62, 0), new Color(1, 0.955f, 0.86f), 2.0f, 0.90f),
            _ => (new Vector3(25, -118, 0), new Color(1, 0.89f, 0.74f), 2.0f, 0.88f),                   // 夕方が近い
        };
        sun.transform.rotation = Quaternion.Euler(angle);
        (sun.color, sun.intensity, sun.shadowStrength) = (color, power, shadow);
        view.sun = sun;
        var soft = course.Id is CourseId.SiloFarm ? 1.05f : 0.84f;
        view.skyLight = Color.Lerp(zenith, Color.white, 0.25f) * soft;
        view.sideLight = Color.Lerp(haze, new(0.6f, 0.6f, 0.5f), 0.4f) * (soft * 0.72f);
        view.groundLight = new Color(0.34f, 0.32f, 0.22f) * soft;
        view.haze = haze;
        (view.hazeNear, view.hazeFar) = course.Id is CourseId.SiloFarm ? (60, 620) : (90, 820);
    }

    void Patches()
    {
        Material Of(string name, Texture2D map, Color color, float gloss, float arrow, Vector2 tiling)
        {
            var x = Make("Patch", name);
            x.SetTexture("_BaseMap", map);
            x.SetColor("_BaseColor", color);
            x.SetFloat("_Gloss", gloss);
            x.SetFloat("_Arrow", arrow);
            x.SetVector("_Tiling", tiling);
            return x;
        }
        var clover = AssetUtil.SaveTexture("Farm/Clover.png", 256, 256, static (u, v) =>
        {
            // 三つ葉を敷き詰める
            const int n = 9;
            var best = new Color(0.10f, 0.26f, 0.07f);
            float x = u * n, y = v * n;
            for (var j = -1; j <= 1; j++)
                for (var i = -1; i <= 1; i++)
                {
                    int gx = Mathf.FloorToInt(x) + i, gy = Mathf.FloorToInt(y) + j, hash = Math.Abs(((gx + n) % n * 73 + (gy + n) % n * 151) * 37 % 101);
                    var d = new Vector2(x - gx - 0.5f - (hash % 7 - 3) * 0.06f, y - gy - 0.5f - (hash % 5 - 2) * 0.08f);
                    for (var k = 0; k < 3; k++)
                    {
                        var a = (k * 120 + hash * 3.6f) * Mathf.Deg2Rad;
                        var q = d - new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.27f;
                        if (q.magnitude < 0.27f) best = Color.Lerp(new(0.16f, 0.46f, 0.13f), new(0.36f, 0.68f, 0.24f), 1 - q.magnitude / 0.27f + hash % 10 * 0.03f);
                    }
                }
            return best;
        });
        var mud = AssetUtil.SaveTexture("Farm/Mud.png", 256, 256, static (u, v) => Color.Lerp(new(0.13f, 0.085f, 0.05f), new(0.34f, 0.24f, 0.15f), AssetUtil.Tile(u, v, 6, 3) * 0.6f + AssetUtil.Tile(u, v, 22, 8) * 0.4f));
        var chalk = AssetUtil.SaveTexture("Farm/Chalk.png", 512, 128, static (u, v) =>
        {
            var worn = AssetUtil.Tile(u * 0.5f, v * 0.3f, 70, 5) * 0.6f + AssetUtil.Tile(u, v, 16, 2) * 0.4f;
            return new(0.93f, 0.92f, 0.88f, Mathf.SmoothStep(0.30f, 0.52f, worn + Mathf.Min(v, 1 - v) * 0.55f));
        });
        var i = 0;
        foreach (var x in course.Clovers) Put(land.Patch("Clover" + i++, x, 0.035f, true), Of("Clover", clover, Color.white, 0, 1, new(x.HalfWidth, x.Length / 2)));
        foreach (var x in course.Muds) Put(land.Patch("Mud" + i++, x, 0.03f, true), Of("Mud", mud, Color.white, 1, 0, new(1, x.Length / x.HalfWidth / 2)));
        var half = course.Half(0);
        Put(land.Patch("StartLine", new(0, 0, 0.9f, half), 0.03f, false), Of("Chalk", chalk, Color.white, 0, 0, new(2, 1)));
        // 整列する枠
        for (var k = 0; k < 8; k++) Put(land.Patch("Grid" + k, new(course.Length - 5 - k * 2.6f + 1.4f, k % 2 == 0 ? -2.2f : 2.2f, 0.22f, 1.2f), 0.028f, false), Of("Chalk", chalk, Color.white, 0, 0, new(1, 0.4f)));
    }

    void Ramps()
    {
        foreach (var (area, height) in course.Ramps)
        {
            const int steps = 10;
            Vector3 P(int i, float side, bool top) => Along(area.S + i / (float)steps * area.Length, area.Side + side * area.HalfWidth) + Vector3.up * (top ? height * i / steps + 0.02f : -0.2f);
            for (var i = 0; i < steps; i++)
            {
                // 板の1枚おきに黄色を塗り、遠くからでも台だと分かるようにする
                var paint = i % 2 == 0 ? m.Plank(true) : m.Tinted("PlankYellow", m.Wood, new(1.35f, 0.95f, 0.18f), 1.5f);
                solid.Quad(paint, P(i, -1, true), P(i + 1, -1, true), P(i + 1, 1, true), P(i, 1, true));
                solid.Quad(m.Plank(), P(i + 1, -1, false), P(i + 1, -1, true), P(i, -1, true), P(i, -1, false));
                solid.Quad(m.Plank(), P(i, 1, false), P(i, 1, true), P(i + 1, 1, true), P(i + 1, 1, false));
            }
            solid.Quad(m.Plank(), P(steps, 1, false), P(steps, 1, true), P(steps, -1, true), P(steps, -1, false));
            foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                var at = P(steps, side, true);
                solid.Bar(m.Plank(), at + Vector3.down * height, at + Vector3.up * 1.3f, 0.12f, 0.12f);
                solid.Quad(m.Gloss(0xE0352B), at + Vector3.up * 1.3f, at + Vector3.up * 1.3f, at + Vector3.up * 1.05f + U(course.Forward(area.S)) * 0.6f, at + Vector3.up * 0.8f);
                solid.Quad(m.Gloss(0xE0352B), at + Vector3.up * 0.8f, at + Vector3.up * 1.05f + U(course.Forward(area.S)) * 0.6f, at + Vector3.up * 1.3f, at + Vector3.up * 1.3f);
            }
        }
    }

    // ---- 道の縁 ----

    void Edges()
    {
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            const float gap = 2.7f;
            var n = Mathf.RoundToInt(course.Length / gap);
            Vector3 Post(int i) { var s = i % n / (float)n * course.Length; var p = Along(s, side * (Fence(s) + 0.35f)); return p; }
            for (var i = 0; i < n; i++)
            {
                var s = i / (float)n * course.Length;
                if (course.Id is CourseId.GrainRoad) { Crops(s, course.Length / n, side); continue; }
                Vector3 a = Post(i), b = Post(i + 1);
                // 写真に合わせ、丘のコースの右側は針金の柵
                var wire = course.Id is CourseId.BarnHill && side > 0;
                var tall = wire ? 1.35f : 1.30f;
                var lean = Quaternion.Euler(R(-3, 3), R(0, 360), R(-3, 3));
                solid.At(Matrix4x4.TRS(a, lean, Vector3.one), () => solid.Rod(m.Plank(true), Vector3.down * 0.4f, Vector3.up * tall, wire ? 0.075f : 0.095f, 6));
                if (wire)
                    foreach (var y in (ReadOnlySpan<float>)[0.4f, 0.75f, 1.1f]) solid.Bar(m.Metal(0x777B7E), a + Vector3.up * y, b + Vector3.up * y, 0.018f, 0.018f);
                else
                    foreach (var y in (ReadOnlySpan<float>)[0.42f, 0.78f, 1.12f]) solid.Bar(m.Plank(true), a + new Vector3(0, y + R(-0.03f, 0.03f), 0), b + new Vector3(0, y + R(-0.03f, 0.03f), 0), 0.05f, 0.14f);
            }
        }
    }

    /// <summary>左は麦、右はとうもろこし。畑の奥まで板を並べ、上から見ても埋まって見えるようにする。</summary>
    void Crops(float s, float length, float side)
    {
        var isCorn = side > 0 ^ (s > course.Length * 0.45f && s < course.Length * 0.75f);
        var (batch, height, wide) = isCorn ? (corn, 2.35f, 7.6f) : (wheat, 1.15f, 4.4f);
        float u0 = s / wide, u1 = (s + length) / wide;
        for (var row = 0; row < 26; row++)
        {
            var off = row < 5 ? row * 0.7f : 3.5f + (row - 5) * 1.9f;
            Vector3 At(float x)
            {
                var p = Along(x % course.Length, side * (Fence(x % course.Length) + 0.5f + off));
                p.y = land.Height(p.x, p.z);
                return p;
            }
            Vector3 a = At(s), b = At(s + length);
            // 隣を通る道や建物には植えない
            var (near, d) = land.Near((a + b) / 2);
            if (d < Fence(near) + 0.5f + off * 0.97f - 0.4f || d < Fence(near) + 0.35f || Blocked((a + b) / 2, 0)) break;
            var tall = height * R(0.94f, 1.08f);
            var shift = row * 0.37f;
            var shade = R(0.9f, 1.05f) * (row == 0 ? 1 : 0.94f);
            batch.Card(a, b, Vector3.up * tall, new(u0 + shift, 0, u1 - u0, 1), (Vector3.up * 0.8f - side * U(course.Right(s))).normalized, shade, 1);
            if (row < 5 || row > 24) continue;
            // 奥は、穂の高さに寝かせた板で埋める
            Vector3 c = At2(s, off + 1.9f), e = At2(s + length, off + 1.9f);
            Flat(batch, a, b, c, e, height * 0.80f, u0 + shift, u1 - u0, shade * 0.9f);
        }

        Vector3 At2(float x, float off)
        {
            var p = Along(x % course.Length, side * (Fence(x % course.Length) + 0.5f + off));
            p.y = land.Height(p.x, p.z);
            return p;
        }
    }

    static void Flat(PlantBatch batch, Vector3 a, Vector3 b, Vector3 c, Vector3 e, float lift, float u, float du, float shade)
    {
        var up = Vector3.up * lift;
        batch.Card(a + up, b + up, (c - a + e - b) / 2, new(u, 0.42f, du, 0.24f), Vector3.up, shade, 0, 1);
    }

    bool Blocked(Vector3 p, float margin)
    {
        foreach (var (at, radius) in taken) if (new Vector2(p.x - at.x, p.z - at.z).magnitude < radius + margin) return true;
        return false;
    }

    // ---- 目印 ----

    TextMeshPro Text(string text, Vector3 at, Quaternion look, Vector2 size, Color color)
    {
        var t = new GameObject("Text").AddComponent<TextMeshPro>();
        t.transform.SetParent(root, false);
        t.transform.SetPositionAndRotation(at, look);
        t.rectTransform.sizeDelta = size;
        (t.text, t.color, t.alignment, t.textWrappingMode) = (text, color, TextAlignmentOptions.Center, TextWrappingModes.NoWrap);
        (t.enableAutoSizing, t.fontSizeMin, t.fontSizeMax) = (true, 1, 60);
        t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return t;
    }

    /// <summary>スタートとゴールの門。</summary>
    void Gate()
    {
        var at = Along(0, 0);
        var w = Fence(0) - 0.4f;
        solid.At(at, Yaw(0), () =>
        {
            foreach (var x in (ReadOnlySpan<float>)[-w, w])
            {
                solid.Rod(m.Plank(true), new(x, -0.5f, 0), new(x, 6.4f, 0), 0.24f, 10);
                for (var y = 0; y < 5; y++) solid.Ring4(m.Matte(y % 2 == 0 ? 0xD8322B : 0xF3EFE4), new(x, 0.9f + y * 0.45f, 0), 0.25f, 0.06f);
                Buildings.Bale(solid, m, new(x + Mathf.Sign(x) * 0.2f, 0.35f, -0.9f), new(1.3f, 0.7f, 0.8f), 3);
                Buildings.Bale(solid, m, new(x + Mathf.Sign(x) * 0.1f, 0.35f, 0.9f), new(1.3f, 0.7f, 0.8f), 5);
            }
            solid.Box(m.Gloss(0x8E1F1B), new(0, 5.6f, 0), new(w * 2 + 1.2f, 1.7f, 0.22f));
            solid.Box(m.Gloss(0xF2C230), new(0, 6.48f, 0), new(w * 2 + 1.4f, 0.12f, 0.3f));
            solid.Box(m.Gloss(0xF2C230), new(0, 4.72f, 0), new(w * 2 + 1.4f, 0.12f, 0.3f));
            // 白黒の旗模様
            for (var i = 0; i < 40; i++) for (var k = 0; k < 2; k++) solid.Box(m.Matte((i + k) % 2 == 0 ? 0x141414 : 0xF4F2EC), new(-w + (i + 0.5f) * w / 20, 4.5f - k * 0.2f, 0), new(w / 20, 0.2f, 0.06f));
            solid.Bag(m.Matte(0xF7F3E8), new(0, 7.0f, 0), new(2.0f, 1.2f, 0.9f), 0.35f, 4); // 看板の上の羊
            solid.Bag(m.Matte(0x2A2422), new(1.05f, 7.1f, 0), new(0.7f, 0.55f, 0.5f), 0.08f, 2);
        });
        foreach (var back in (ReadOnlySpan<bool>)[false, true])
        {
            var look = Quaternion.Euler(0, Yaw(0) + (back ? 180 : 0), 0);
            Text("おっさん羊ダービー", at + Vector3.up * 5.62f + look * new Vector3(0, 0, -0.13f), look, new(w * 2 - 1, 1.4f), new Color(1, 0.95f, 0.80f));
        }
    }

    void Signs()
    {
        // 曲がり角の外側の矢印
        for (float s = 0, last = -99; s < course.Length; s += 3)
        {
            var bend = course.Bend(s);
            if (Mathf.Abs(bend) < 0.021f || s - last < 8.5f) continue;
            last = s;
            var side = -Mathf.Sign(bend);
            var p = Along(s, side * (Fence(s) + 1.1f));
            p.y = land.Height(p.x, p.z);
            solid.At(p, Yaw(s - 14), () =>
            {
                foreach (var x in (ReadOnlySpan<float>)[-0.6f, 0.6f]) solid.Bar(m.Plank(true), new(x, -0.3f, 0.06f), new(x, 2.4f, 0.06f), 0.1f, 0.1f);
                solid.Box(m.Gloss(0xF4F1E6), new(0, 1.75f, 0), new(1.9f, 1.1f, 0.06f));
                var d = -side; // 曲がる向き。右が正
                for (var k = -1; k <= 1; k++)
                {
                    var x = k * 0.55f;
                    Vector3 tip = new(x + d * 0.24f, 1.75f, -0.04f), up = new(x - d * 0.14f, 2.18f, -0.04f), low = new(x - d * 0.14f, 1.32f, -0.04f), wide = new(0.24f, 0, 0);
                    Stroke(up, tip, wide); Stroke(tip, low, wide);
                }
                void Stroke(Vector3 a, Vector3 b, Vector3 w)
                {
                    if (a.y < b.y) (a, b) = (b, a);
                    solid.Quad(m.Gloss(0xD22A22), b - w / 2, a - w / 2, a + w / 2, b + w / 2);
                }
            });
        }
        // 直線には広告
        string[] words = ["羊毛100％", "加齢臭注意", "腰痛に、羊。", "ジンギスカン禁止", "毛が三本", "昭和の足腰", "モーニングは羊乳", "飲んだら乗るな", "ひざに来る", "健康診断 受けた？", "羊にも有休を", "ただいま発毛中"];
        var n = (int)course.Id * 4;
        for (float s = 24, last = -99; s < course.Length - 20; s += 4)
        {
            if (Mathf.Abs(course.Bend(s)) > 0.007f || Mathf.Abs(course.Bend(s + 10)) > 0.012f || s - last < 62) continue;
            last = s;
            var side = n % 2 == 0 ? 1f : -1f;
            var p = Along(s, side * (Fence(s) + (course.Id is CourseId.GrainRoad ? 0.1f : 1.0f)));
            p.y = land.Height(p.x, p.z);
            var look = Quaternion.Euler(0, Yaw(s) + side * 48, 0);
            var (board, ink) = (n % 3) switch { 0 => (0x1F5A3A, new Color(1, 0.95f, 0.8f)), 1 => (0xF1E4C4, new Color(0.55f, 0.09f, 0.07f)), _ => (0x23407E, new Color(1, 0.95f, 0.85f)) };
            solid.At(p, look.eulerAngles.y, () =>
            {
                foreach (var x in (ReadOnlySpan<float>)[-1.7f, 1.7f]) solid.Bar(m.Plank(true), new(x, -0.3f, 0.08f), new(x, 3.1f, 0.08f), 0.13f, 0.13f);
                solid.Box(m.Gloss(board), new(0, 2.3f, 0), new(4.2f, 1.25f, 0.08f));
                solid.Box(m.Plank(), new(0, 2.98f, 0), new(4.4f, 0.12f, 0.14f));
                solid.Box(m.Plank(), new(0, 1.62f, 0), new(4.4f, 0.12f, 0.14f));
            });
            Text(words[n++ % words.Length], p + Vector3.up * 2.3f + look * new Vector3(0, 0, -0.055f), look, new(3.9f, 1.0f), ink);
        }
    }

    /// <summary>望みの所の近くで、道から radius 以上離れた空き地を探して置く。</summary>
    void Place(Vector2 wish, float radius, float faceTo, Action draw)
    {
        Vector3 best = default;
        var score = float.MaxValue;
        for (var i = 0; i < 400; i++)
        {
            var p = new Vector3(wish.x + R(-1, 1) * i * 0.25f, 0, wish.y + R(-1, 1) * i * 0.25f);
            var (s, d) = land.Near(p);
            if (d < Fence(s) + radius + 1.5f || Blocked(p, radius)) continue;
            var cost = new Vector2(p.x - wish.x, p.z - wish.y).magnitude;
            if (cost < score) (best, score) = (p, cost);
        }
        if (score == float.MaxValue) throw new InvalidOperationException($"{course.Name}: 建物を置く所がありません {wish}");
        taken.Add((best, radius));
        // 傾いた所でも床が浮かないよう、低い側に合わせる
        best.y = land.Height(best.x, best.z);
        for (var k = 0; k < 8; k++) { var q = best + Quaternion.Euler(0, k * 45, 0) * Vector3.forward * radius * 0.7f; best.y = Mathf.Min(best.y, land.Height(q.x, q.z)); }
        // 0 なら近くの道へ正面を向ける
        var to = Along(land.Near(best).S, 0) - best;
        solid.At(best, faceTo != 0 ? faceTo : Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, draw);
    }

    void Landmarks()
    {
        var red = m.Tinted("BarnRed", m.Wood, new(0.95f, 0.22f, 0.16f), 2.2f);
        var dark = m.Tinted("RoofBrown", m.Tin, new(0.50f, 0.43f, 0.37f), 2.4f);
        var white = m.Tinted("RoofWhite", m.Tin, new(1.1f, 1.1f, 1.1f), 2.4f);
        void Yard(float x, float z)
        {
            Place(new(x, z), 5, 0, () =>
            {
                for (var i = 0; i < 9; i++) Buildings.Bale(solid, m, new(i % 3 * 1.5f - 1.5f + i / 3 * 0.35f, 0.4f + i / 3 * 0.75f - 0.05f, R(-0.1f, 0.1f)), new(1.45f, 0.78f, 1.0f), i);
            });
        }
        void Rolls(float x, float z, int count)
        {
            for (var i = 0; i < count; i++) Place(new(x + R(-26, 26), z + R(-26, 26)), 1.6f, R(1, 360), () => Buildings.Roll(solid, m, new(0, 0.86f, 0), 0.88f, 1.35f));
        }
        void Complex() // サイロと倉庫（IMG_5246）
        {
            Buildings.Shed(solid, m, new(19, 5.4f, 13));
            solid.At(new(-5, 0, -13), 0, () => Buildings.Silo(solid, m, 4.2f, 10));
            solid.At(new(5.5f, 0, -13), 0, () => Buildings.Silo(solid, m, 4.2f, 10));
            solid.At(new(-13.5f, 0, -8), 0, () => Buildings.Silo(solid, m, 2.6f, 8));
            solid.At(new(0.2f, 0, -19), 0, () => Buildings.Tower(solid, m, 18, [new(-5.2f, 12.2f, 6), new(5.3f, 12.2f, 6), new(-13.7f, 9.5f, 11)]));
        }
        switch (course.Id)
        {
            case CourseId.SiloFarm:
                Place(new(30, 40), 21, 0, Complex);
                Place(new(70, 128), 9, 0, () => Buildings.Shed(solid, m, new(12, 4.2f, 9)));
                Place(new(-32, 96), 7, 0, () => Buildings.House(solid, m));
                Place(new(80, 20), 3, 0, () => Buildings.Windmill(solid, m));
                Place(new(172, 70), 12, 0, () => Buildings.Barn(solid, m, 11, 17, red, white));
                Place(new(150, -20), 8, 0, () => { Buildings.Silo(solid, m, 3, 9); solid.At(new(5.5f, 0, -2), 0, () => Buildings.Silo(solid, m, 2.4f, 7.5f)); });
                Yard(20, 100); Yard(180, 5); Rolls(80, -40, 12); Rolls(190, 90, 10); Rolls(-50, 20, 8);
                break;
            case CourseId.GrainRoad:
                Place(new(-40, 85), 13, 0, () => Buildings.Barn(solid, m, 11, 16, red, white));
                Place(new(36, 30), 8, 0, () => { Buildings.Silo(solid, m, 3.2f, 12); solid.At(new(7, 0, -1), 0, () => Buildings.Silo(solid, m, 2.4f, 9)); });
                Place(new(-150, 20), 9, 0, () => Buildings.Shed(solid, m, new(13, 4.6f, 9)));
                Place(new(-40, -72), 3, 0, () => Buildings.Windmill(solid, m));
                Place(new(100, -30), 8, 0, () => Buildings.House(solid, m));
                Place(new(30, -160), 10, 0, () => Buildings.Barn(solid, m, 9, 13, red, dark));
                Yard(-20, 60); Yard(40, -80);
                break;
            default:
                Place(new(-34, 34), 13, 0, () => Buildings.Barn(solid, m, 12, 17, red, dark));
                Place(new(-30, 8), 7, 0, () => Buildings.House(solid, m));
                Place(new(-38, 62), 9, 0, () => Buildings.Shed(solid, m, new(13, 4.2f, 8)));
                Place(new(92, 50), 12, 0, () => Buildings.Barn(solid, m, 11, 15, red, white));
                Place(new(108, 80), 3, 0, () => Buildings.Windmill(solid, m));
                Place(new(100, -60), 8, 0, () => { Buildings.Silo(solid, m, 3, 10); solid.At(new(6, 0, 0), 0, () => Buildings.Silo(solid, m, 2.4f, 8)); });
                Yard(40, 70); Yard(120, -30); Rolls(80, 0, 14); Rolls(200, 60, 8); Rolls(40, -40, 8);
                break;
        }
    }

    void Trees()
    {
        var count = course.Id is CourseId.SiloFarm ? 26 : course.Id is CourseId.GrainRoad ? 20 : 44;
        for (int i = 0, made = 0; i < 900 && made < count; i++)
        {
            var p = land.Center + new Vector3(R(-190, 190), 0, R(-190, 190));
            var (s, d) = land.Near(p);
            var height = R(5.5f, 10);
            if (d < Fence(s) + height * 0.42f + (course.Id is CourseId.GrainRoad ? 8 : 1) || Blocked(p, 5)) continue;
            p.y = land.Height(p.x, p.z);
            Buildings.Tree(solid, leaves, m, p, height, random);
            taken.Add((p, 3));
            made++;
        }
    }

    /// <summary>柵の外で草を食べながら見物する羊。</summary>
    void Watchers(CourseView view)
    {
        if (course.Id is CourseId.GrainRoad) return; // 畑の中には入れない
        List<Vector4> spots = [];
        for (var i = 0; i < 10; i++)
        {
            var s = course.Repeat(i < 5 ? 8 + i * 6 : course.Length * (i - 4) / 6.5f + 9);
            var side = i % 2 == 0 ? 1f : -1f;
            var p = Along(s, side * (Fence(s) + 2.2f + i % 3 * 0.8f));
            var (near, d) = land.Near(p);
            if (Blocked(p, 1) || d < Fence(near) + 1.5f) continue;
            spots.Add(new(p.x, land.Height(p.x, p.z), p.z, Yaw(s) - side * 90 + R(-35, 35)));
        }
        view.watchers = [.. spots];
    }

    void Tufts()
    {
        // 道の縁から柵の外まで。縁ほど密に
        for (float s = 0; s < course.Length; s += 0.26f)
            foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                var half = course.Half(s);
                for (var k = 0; k < 3; k++)
                {
                    var off = k == 0 ? R(0.35f, 1.4f) : k == 1 ? R(1.2f, 4.2f) : R(3, course.Id is CourseId.GrainRoad ? 3.6f : 9);
                    if (Mathf.PerlinNoise(s * 0.21f + side * 9, off * 0.6f + 3) < 0.36f) continue;
                    var p = Along(s, side * (half + off));
                    if (land.Near(p) is var (near, d) && d < course.Half(near) + 0.3f || Blocked(p, 0)) continue;
                    p.y = off < Terrain.Shoulder ? p.y - 0.03f : land.Height(p.x, p.z) - 0.04f;
                    grass.Tuft(p, R(0.20f, 0.50f) * (off > 2 ? 1.25f : 1), R(0, 180), random.Next(4), R(0.80f, 1.15f));
                }
            }
    }
}
