using System;
using System.Collections.Generic;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Race;
using MessagePipe;
using R3;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;
using Random = UnityEngine.Random;

namespace SheepDerby.View;

/// <summary>
/// 砂埃・火花・舞う毛・干し草のくず。全部を2つのメッシュにまとめて描くので、同時に多く出ても軽い。
/// </summary>
public sealed class RaceEffects : MonoBehaviour
{
    enum Shape : byte { Sprite, Blob, Star, Ring, Streak, Chip }

    /// <summary>絵のマス。並びは UiAssets の EffectAtlas と同じ。</summary>
    enum Cell : byte { Soft, Solid, FireA, FireB, DustA, DustB, Rays, Burst }

    struct Piece
    {
        public Shape Shape;
        public Cell Cell;
        /// <summary>正なら炎の色、負なら光。Gone は消えるまでに燃え尽きる割合。</summary>
        public float Heat, Gone;
        public Vector3 Position, Velocity, Axis;
        /// <summary>Age を負にすると、その秒数だけ遅れて出る。</summary>
        public float Age, Life, Size, Grow, Spin, Angle, Gravity, Drag;
        public Color32 From, To;
        /// <summary>弾む地面の高さ。</summary>
        public float Floor;
    }

    const int MaxPieces = 2600;

    [SerializeField] internal Material blend, solid;

    readonly Piece[] pieces = new Piece[MaxPieces];
    int count;
    Mesh blendMesh, solidMesh;
    readonly List<Vector3> bv = [], sv = [], sn = [];
    readonly List<Color32> bc = [], sc = [];
    readonly List<Vector4> bu = [];
    readonly List<int> bi = [], si = [];
    Camera cam;
    Light glow;
    float glowPower, glowAge = 1;

    [Inject]
    public void Construct(RaceCamera camera, ISubscriber<RaceEvent> events)
    {
        cam = camera.Camera;
        Initialize();
        events.Subscribe(e => On(e)).AddTo(this);
    }

    /// <summary>注入なしで使うとき（静止画の確認）に呼ぶ。</summary>
    internal void Initialize(Camera camera = null)
    {
        if (camera != null) cam = camera;
        if (blendMesh != null) return;
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        blendMesh = Child("Blend", blend);
        solidMesh = Child("Solid", solid);
        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        (glow.type, glow.color, glow.range, glow.shadows, glow.enabled) = (LightType.Point, new(1, 0.62f, 0.28f), 6.5f, LightShadows.None, false);
    }

    Mesh Child(string label, Material material)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var mesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        (r.sharedMaterial, r.shadowCastingMode, r.receiveShadows) = (material, ShadowCastingMode.Off, false);
        return mesh;
    }

    // ---- 部品 ----

    /// <summary>いま効果を出している所の地面の高さ。起伏のあるコースで、くずが地面に落ちるようにする。</summary>
    public float Floor { get; set; }

    void Add(Piece p)
    {
        p.Floor = Floor + 0.03f;
        if (count < MaxPieces) pieces[count++] = p;
        else pieces[Random.Range(0, MaxPieces)] = p;
    }

    void Sprite(Cell cell, Vector3 at, Vector3 velocity, float size, float grow, float life, Color32 from, Color32 to, float heat = 0, float gone = 0, float delay = 0, float drag = 3, float gravity = 0) =>
        Add(new() { Shape = Shape.Sprite, Cell = cell, Position = at, Velocity = velocity, Size = size, Grow = grow, Life = life, From = from, To = to, Heat = heat, Gone = gone, Age = -delay, Drag = drag, Gravity = gravity, Angle = Random.value * 360, Spin = cell is Cell.Rays or Cell.Burst ? 0 : Random.Range(-50, 50) });

    static Cell AnyFire => Random.value < 0.5f ? Cell.FireA : Cell.FireB;
    static Cell AnyDust => Random.value < 0.5f ? Cell.DustA : Cell.DustB;

    void Star(Vector3 at, float size, float life, Color32 from, Color32 to, float angle) =>
        Add(new() { Shape = Shape.Star, Position = at, Size = size, Grow = -0.5f, Life = life, From = from, To = to, Angle = angle });

    void Ring(Vector3 at, float size, float grow, float life, Color32 color, Vector3 axis = default) =>
        Add(new() { Shape = Shape.Ring, Position = at, Size = size, Grow = grow, Life = life, From = color, To = Fade(color), Axis = axis });

    void Streaks(Vector3 at, Vector3 direction, int n, float speed, float size, float life, Color32 color)
    {
        for (var i = 0; i < n; i++)
        {
            var d = (direction + Random.onUnitSphere * 0.9f).normalized;
            Add(new() { Shape = Shape.Streak, Position = at + d * 0.12f, Velocity = d * (speed * Random.Range(0.5f, 1.1f)), Size = size * Random.Range(0.7f, 1.3f), Life = life * Random.Range(0.7f, 1.2f), From = color, To = Fade(color), Gravity = 6, Drag = 2.5f, Heat = -1.6f });
        }
    }

    void Chips(Vector3 at, Vector3 direction, int n, float speed, float size, float life, params Color32[] colors)
    {
        for (var i = 0; i < n; i++)
        {
            var c = colors[i % colors.Length];
            Add(new()
            {
                Shape = Shape.Chip, Position = at + Random.insideUnitSphere * 0.15f, Velocity = (direction * 0.8f + Random.onUnitSphere + Vector3.up * 0.7f) * (speed * Random.Range(0.35f, 1)),
                Size = size * Random.Range(0.5f, 1.4f), Life = life * Random.Range(0.6f, 1.2f), From = c, To = c, Gravity = 13, Drag = 0.4f, Axis = Random.onUnitSphere, Spin = Random.Range(-900, 900),
            });
        }
    }

    /// <summary>足元から輪になって広がる砂埃。</summary>
    void Dust(Vector3 at, int n, float size, Color32 color, float spread = 1.6f)
    {
        for (var i = 0; i < n; i++)
        {
            var d = Quaternion.Euler(0, i * 360f / n + Random.Range(-20, 20), 0) * Vector3.forward;
            Sprite(AnyDust, at + d * 0.15f + Vector3.up * (size * 0.6f), d * (spread * Random.Range(0.6f, 1.3f)) + Vector3.up * Random.Range(0.2f, 0.8f), size * Random.Range(0.8f, 1.3f), 1.7f, Random.Range(0.45f, 0.8f), color, Fade(color), gone: 0.55f);
        }
    }

    static Color32 Fade(Color32 c) => new(c.r, c.g, c.b, 0);
    static Color32 Hex(int rgb, byte a = 255) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, a);
    static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    static readonly Color32 White = Hex(0xFFFDF2), Yellow = Hex(0xFFD21E), Orange = Hex(0xFF7A1A), Red = Hex(0xF0452E), Green = Hex(0x8FE05A), Blue = Hex(0x6FC6FF), Sand = Hex(0xD9C29A, 135), Mud = Hex(0x4A3322), Straw = Hex(0xE2BC5C), StrawDark = Hex(0xB98A36), Glow = Hex(0xFFB45A, 200), Rayed = Hex(0xFFE2A8, 230);

    /// <summary>ドリフトの溜まり具合の色。溜まる前は砂の色。</summary>
    public static Color32 Charge(int level) => level switch { 1 => Blue, 2 => Orange, >= 3 => Hex(0xFF5AD0), _ => Sand };

    // ---- 走りに付いてくる物。毎フレーム呼ぶ ----

    /// <summary>蹴り上げる砂。</summary>
    public void Kick(Vector3 foot, Vector3 velocity, float strength, bool grass, bool mud)
    {
        var back = -velocity * 0.10f;
        if (mud) { Splash(foot, 3, Mud); return; }
        var color = grass ? Hex(0xB9C08A, 90) : Sand;
        Sprite(AnyDust, foot + Random.insideUnitSphere * 0.12f + Vector3.up * 0.10f, back + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.4f, 1.1f), Random.Range(-0.6f, 0.6f)), 0.16f + 0.16f * strength, 1.9f, Random.Range(0.45f, 0.85f), color, Fade(color), gone: 0.55f);
        if (Random.value < 0.35f * strength) Chips(foot, Vector3.up + back * 0.2f, 1, 3, 0.03f, 0.7f, grass ? Hex(0x5E8A35) : Hex(0xA98A5E));
    }

    /// <summary>ドリフトの火花。溜まった段で色が変わる。</summary>
    public void Drift(Vector3 foot, Vector3 velocity, int level)
    {
        Sprite(AnyDust, foot + Vector3.up * 0.14f, -velocity * 0.05f + Vector3.up * 0.9f + Random.insideUnitSphere * 0.7f, 0.28f, 1.8f, 0.6f, Sand, Fade(Sand), gone: 0.55f);
        if (level == 0) return;
        var color = Charge(level);
        Streaks(foot + Vector3.up * 0.08f, (-velocity.normalized + Vector3.up * 0.8f), 1 + level, 5 + level * 1.5f, 0.022f + 0.005f * level, 0.32f, color);
        if (Random.value < 0.5f) Sprite(Cell.Soft, foot + Vector3.up * 0.15f, default, 0.26f + 0.06f * level, 0.4f, 0.10f, color, Fade(color), heat: -0.8f);
    }

    /// <summary>加速中に後ろへ流れる光と、舞う干し草。</summary>
    public void Rush(Vector3 at, Vector3 velocity, bool golden)
    {
        var side = Random.insideUnitSphere * 0.75f;
        var color = golden ? Yellow : Orange;
        Add(new() { Shape = Shape.Streak, Position = at + side, Velocity = velocity * 0.35f, Size = 0.03f, Life = 0.24f, From = color, To = Fade(color), Drag = 2, Heat = -1.3f });
        if (golden) { if (Random.value < 0.5f) Add(new() { Shape = Shape.Streak, Position = at + side, Velocity = Vector3.up * 1.6f, Size = 0.022f, Life = 0.5f, From = Yellow, To = Fade(White), Heat = -1.6f }); }
        else Sprite(AnyFire, at + side * 0.4f - velocity.normalized * 0.75f - Vector3.up * 0.35f, velocity * 0.82f + Vector3.up * 0.4f, Random.Range(0.07f, 0.14f), 0.5f, Random.Range(0.12f, 0.2f), White, White, heat: 1, gone: 1);
    }

    /// <summary>転がる干し草の通ったあと。</summary>
    public void Trail(Vector3 at, bool sparks)
    {
        if (sparks) { Streaks(at, Vector3.up, 1, 3, 0.02f, 0.25f, Blue); return; }
        Sprite(AnyDust, at + Vector3.up * 0.2f, Vector3.up * 0.6f, 0.3f, 1.6f, 0.6f, Sand, Fade(Sand), gone: 0.55f);
        Chips(at + Vector3.up * 0.3f, Vector3.up, 1, 2, 0.05f, 0.8f, Straw, StrawDark);
    }

    void Splash(Vector3 at, int n, Color32 c)
    {
        for (var i = 0; i < n; i++)
            Add(new() { Shape = Shape.Blob, Position = at + Vector3.up * 0.05f, Velocity = (Random.onUnitSphere + Vector3.up * 1.4f) * Random.Range(1.2f, 3), Size = Random.Range(0.03f, 0.08f), Life = Random.Range(0.4f, 0.7f), From = c, To = Fade(c), Gravity = 10, Drag = 1.2f });
    }

    /// <summary>ぶつかった瞬間の閃光と火花。</summary>
    void Mark(Vector3 at, float k, Color32 color)
    {
        at += (cam.transform.position - at).normalized * 0.5f; // 体に埋もれないよう手前に出す
        Flash(at, Mathf.Lerp(2, 7, k));
        Sprite(Cell.Rays, at, default, Mathf.Lerp(0.7f, 1.6f, k), 0.5f, 0.14f, Rayed, Fade(Rayed), heat: -0.8f);
        Star(at, Mathf.Lerp(0.5f, 1.1f, k), 0.18f, color, Fade(color), Random.value * 360);
        if (k > 0.3f) Ring(at, Mathf.Lerp(0.2f, 0.4f, k), 2.2f, 0.26f, White);
        Streaks(at, Vector3.up * 0.5f, (int)Mathf.Lerp(4, 16, k), Mathf.Lerp(5, 10, k), 0.035f, 0.35f, color);
    }

    /// <summary>刈られた毛が、もこもこと宙に舞う。</summary>
    void Wool(Vector3 at, int n)
    {
        for (var i = 0; i < n; i++)
        {
            var c = Hex(i % 3 == 0 ? 0xE4DCC8 : 0xFBF7EC, 235);
            Sprite(AnyDust, at + Random.insideUnitSphere * 0.4f, Random.insideUnitSphere * 3.2f + Vector3.up * Random.Range(1, 3.6f), Random.Range(0.07f, 0.17f), 0.4f, Random.Range(0.8f, 1.7f), c, Fade(c), gone: 0.35f, drag: 2.2f, gravity: 1.2f);
        }
    }

    void Burst(Vector3 at, int n, params Color32[] colors) => Chips(at + Vector3.up * 0.5f, Vector3.up, n, 6, 0.08f, 1.2f, colors);

    /// <summary>炎がまわりを一瞬照らす。</summary>
    void Flash(Vector3 at, float power)
    {
        if (power < glowPower * (1 - glowAge)) return;
        (glowPower, glowAge) = (power, 0);
        glow.transform.position = at + Vector3.up * 0.2f;
    }

    // ---- 出来事 ----

    internal void On(in RaceEvent e)
    {
        var at = V(e.Position);
        Floor = at.y;
        var body = at + Vector3.up * 0.9f;
        if ((at - cam.transform.position).sqrMagnitude > 90 * 90) return;
        switch (e.Kind)
        {
            case RaceEventKind.Hop: Dust(at, 4, 0.18f, Sand, 1.2f); break;
            case RaceEventKind.Land: Dust(at, 5 + e.Value / 10, 0.18f + 0.0018f * e.Value, Sand, 2 + e.Value * 0.02f); break;
            case RaceEventKind.DriftLevel: Ring(at + Vector3.up * 0.1f, 0.5f, 1.8f, 0.28f, Charge(e.Value), Vector3.up); Streaks(at, Vector3.up, 8, 6, 0.03f, 0.35f, Charge(e.Value)); break;
            case RaceEventKind.Boost:
                Ring(body, 0.5f, 2.4f, 0.3f, (BoostKind)e.Value is BoostKind.Clover ? Green : Yellow);
                Dust(at, 8, 0.3f, Sand, 2.4f);
                if ((BoostKind)e.Value is BoostKind.Clover) Burst(at, 14, Green, Hex(0x4C9A34));
                if ((BoostKind)e.Value is BoostKind.Hay) Burst(at, 16, Straw, StrawDark);
                break;
            case RaceEventKind.Wall: Mark(body, Mathf.InverseLerp(2, 14, e.Value) * 0.6f, Orange); Chips(body, Vector3.up, 6, 4, 0.06f, 0.9f, Hex(0x7A5A3C), Hex(0xA58260)); break;
            case RaceEventKind.Bump: Mark(body, 0.15f, White); Wool(body, 3); break;
            case RaceEventKind.Ram: Dust(at, 6, 0.26f, Sand, 2); break;
            case RaceEventKind.RamHit: Mark(body, 1, Yellow); Wool(body, 12); break;
            case RaceEventKind.Box: Burst(body, 18, Yellow, White, Red); Ring(body, 0.4f, 2, 0.28f, White); break;
            case RaceEventKind.Shear: Wool(body, 46); Mark(body, 0.4f, Blue); break;
            case RaceEventKind.Spin: Mark(body, 0.8f, Red); Dust(at, 14, 0.36f, Sand, 3); Wool(body, 8); break;
            case RaceEventKind.Startle: Ring(body, 0.3f, 3, 0.4f, Yellow); Streaks(body + Vector3.up, Vector3.up, 8, 5, 0.03f, 0.4f, White); break;
            case RaceEventKind.Regrow: Wool(body, 14); Ring(body, 0.4f, 1.6f, 0.3f, White); break;
            case RaceEventKind.Block: Mark(body, 0.5f, Yellow); break;
            case RaceEventKind.BaleBreak: Burst(at, 46, Straw, StrawDark, Hex(0xF2D88A)); Dust(at, 10, 0.4f, Hex(0xE0C68A, 150), 3); break;
            case RaceEventKind.MoverHit: Mark(body, 0.7f, Orange); Dust(at, 10, 0.34f, Sand, 2.6f); break;
            case RaceEventKind.MudIn: Splash(at, 26, Mud); break;
            case RaceEventKind.ItemUse when (ItemId)e.Value is ItemId.Bell:
                for (var i = 0; i < 4; i++) Ring(body + Vector3.up * 0.4f, 0.5f + i * 0.4f, 6, 0.6f + i * 0.12f, i % 2 == 0 ? Yellow : White, Vector3.up);
                break;
            case RaceEventKind.ItemUse when (ItemId)e.Value is ItemId.Golden: Flash(body, 8); Ring(body, 0.5f, 4, 0.5f, Yellow); Streaks(body, Vector3.up, 30, 8, 0.035f, 0.6f, Yellow); break;
            case RaceEventKind.Finish: Burst(at + Vector3.up * 3, 60, Yellow, Red, White, Blue, Green); break;
        }
    }

    // ---- 描画 ----

    /// <summary>一時停止中は止める。</summary>
    public bool Paused { get; set; }
    void LateUpdate() { if (!Paused) Tick(Time.unscaledDeltaTime); }
    public void Clear() => count = 0;

    internal void Tick(float dt)
    {
        if (blendMesh == null || cam == null) return;
        dt = Mathf.Min(dt, 0.05f);
        foreach (var x in (ReadOnlySpan<List<Vector3>>)[bv, sv, sn]) x.Clear();
        bc.Clear(); sc.Clear(); bu.Clear(); bi.Clear(); si.Clear();

        if (glow != null)
        {
            glowAge = Mathf.Min(1, glowAge + dt / 0.22f);
            glow.intensity = glowPower * (1 - glowAge) * (1 - glowAge);
            glow.enabled = glowAge < 1;
        }
        for (var i = 0; i < count; i++)
        {
            ref var p = ref pieces[i];
            p.Age += dt;
            if (p.Age < 0) continue; // 遅れて出る物
            if (p.Age >= p.Life) { pieces[i--] = pieces[--count]; continue; }
            p.Velocity += Vector3.down * (p.Gravity * dt);
            p.Velocity *= Mathf.Exp(-p.Drag * dt);
            p.Position += p.Velocity * dt;
            if (p.Gravity > 0 && p.Position.y < p.Floor) // 地面で弾んで止まる
            {
                p.Position.y = p.Floor;
                p.Velocity = new(p.Velocity.x * 0.5f, -p.Velocity.y * 0.3f, p.Velocity.z * 0.5f);
                p.Spin *= 0.4f;
            }
            p.Angle += p.Spin * dt;
        }
        // 砂埃 → 炎 → 光 の順に重ねる
        for (var layer = 0; layer < 3; layer++)
            for (var i = 0; i < count; i++)
                if (pieces[i].Age >= 0 && Layer(pieces[i]) == layer) Draw(pieces[i]);
        Upload(blendMesh, bv, bc, bi, bu, null);
        Upload(solidMesh, sv, sc, si, null, sn);
    }

    static int Layer(in Piece p) => p.Shape is not Shape.Sprite || p.Heat < 0 ? 2 : p.Heat > 0 ? 1 : 0;

    static void Upload(Mesh mesh, List<Vector3> v, List<Color32> c, List<int> i, List<Vector4> uv, List<Vector3> n)
    {
        mesh.Clear();
        if (v.Count == 0) return;
        mesh.SetVertices(v);
        mesh.SetColors(c);
        if (uv is not null) mesh.SetUVs(0, uv);
        if (n is not null) mesh.SetNormals(n);
        mesh.SetTriangles(i, 0, false);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000);
    }

    static readonly Vector4 SolidUv = new(0.375f, 0.25f, 0, 0); // 白一色のマス

    void Draw(in Piece p)
    {
        var u = p.Age / p.Life;
        var color = Color32.Lerp(p.From, p.To, u * u);
        var size = p.Size * Mathf.Max(0, 1 + p.Grow * (p.Shape is Shape.Ring ? 1 - (1 - u) * (1 - u) : u));
        var heat = p.Heat > 0 ? p.Heat * (1 - 0.45f * u) : p.Heat;
        var t = cam.transform;
        switch (p.Shape)
        {
            case Shape.Sprite:
            {
                // 煙は急に現れない。目の前の煙は薄くして、道が見えるようにする
                if (p.Heat == 0) color.a = (byte)(color.a * Mathf.Clamp01(u * 9) * Mathf.Clamp01((Vector3.Dot(p.Position - t.position, t.forward) - size * 0.5f - 1.2f) / 3));
                var q = t.rotation * Quaternion.Euler(0, 0, p.Angle);
                Vector3 x = q * Vector3.right * size, y = q * Vector3.up * size;
                var n = bv.Count;
                bv.Add(p.Position - x - y); bv.Add(p.Position + x - y); bv.Add(p.Position + x + y); bv.Add(p.Position - x + y);
                const float edge = 0.003f;
                var (left, bottom, gone) = ((int)p.Cell % 4 * 0.25f, (int)p.Cell / 4 * 0.5f, p.Gone * u);
                Vector4 Uv(float a, float b) => new(left + (a > 0 ? 0.25f - edge : edge), bottom + (b > 0 ? 0.5f - edge : edge), heat, gone);
                bu.Add(Uv(0, 0)); bu.Add(Uv(1, 0)); bu.Add(Uv(1, 1)); bu.Add(Uv(0, 1));
                for (var i = 0; i < 4; i++) bc.Add(color);
                Quad(n);
                break;
            }
            case Shape.Blob: // 縁のはっきりした液体の粒。飛ぶ向きに伸ばす
            {
                var along = p.Velocity.sqrMagnitude > 0.01f ? p.Velocity.normalized : Vector3.up;
                var side = Vector3.Cross(along, t.forward).normalized * size;
                along *= size * (1 + Mathf.Min(1.2f, p.Velocity.magnitude * 0.25f));
                var n = bv.Count;
                bv.Add(p.Position); bu.Add(SolidUv); bc.Add(color);
                const int seg = 10;
                for (var i = 0; i < seg; i++)
                {
                    var a = i * 2 * Mathf.PI / seg;
                    bv.Add(p.Position + side * Mathf.Cos(a) + along * Mathf.Sin(a)); bu.Add(SolidUv); bc.Add(color);
                    bi.Add(n); bi.Add(n + 1 + i); bi.Add(n + 1 + (i + 1) % seg);
                }
                break;
            }
            case Shape.Star:
            {
                // 長短の棘を持つ星形。少し手前に出してキャラに埋もれないようにする
                var center = p.Position + (t.position - p.Position).normalized * 0.35f;
                var q = t.rotation * Quaternion.Euler(0, 0, p.Angle);
                var n = bv.Count;
                bv.Add(center); bu.Add(SolidUv); bc.Add(color);
                const int spikes = 9;
                for (var i = 0; i < spikes * 2; i++)
                {
                    var a = i * Mathf.PI / spikes;
                    var r = size * (i % 2 == 1 ? 0.34f : 0.68f + 0.42f * Mathf.Abs(Mathf.Sin(i * 2.3f)));
                    bv.Add(center + q * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r)); bu.Add(SolidUv); bc.Add(color);
                    bi.Add(n); bi.Add(n + 1 + i); bi.Add(n + 1 + (i + 1) % (spikes * 2));
                }
                break;
            }
            case Shape.Ring:
            {
                var q = p.Axis == default ? t.rotation : Quaternion.LookRotation(p.Axis, Mathf.Abs(p.Axis.y) > 0.9f ? Vector3.forward : Vector3.up);
                // 正面向きの輪は、見かけの大きさを変えずに手前へ寄せ、床や足元で下が欠けないようにする
                var pull = p.Axis == default ? 0.45f : 1;
                var center = Vector3.LerpUnclamped(t.position, p.Position, pull);
                size *= pull;
                var width = size * 0.075f * (1 - u);
                var n = bv.Count;
                const int seg = 48;
                for (var i = 0; i <= seg; i++)
                {
                    var a = i * 2 * Mathf.PI / seg;
                    var d = q * new Vector3(Mathf.Cos(a), Mathf.Sin(a));
                    bv.Add(center + d * size); bv.Add(center + d * (size + width));
                    bu.Add(SolidUv); bu.Add(SolidUv); bc.Add(color); bc.Add(color);
                    if (i < seg) { var k = n + i * 2; bi.Add(k); bi.Add(k + 1); bi.Add(k + 2); bi.Add(k + 1); bi.Add(k + 3); bi.Add(k + 2); }
                }
                break;
            }
            case Shape.Streak:
            {
                var dir = p.Velocity.sqrMagnitude > 0.01f ? p.Velocity.normalized : Vector3.up;
                var side = Vector3.Cross(dir, t.forward).normalized * (size * (1 - u));
                var tail = dir * (size * 9 * (1 - u * 0.6f));
                var n = bv.Count;
                bv.Add(p.Position - tail); bv.Add(p.Position - side); bv.Add(p.Position + dir * size * 2); bv.Add(p.Position + side);
                for (var i = 0; i < 4; i++) { bu.Add(SolidUv with { z = heat }); bc.Add(color); }
                Quad(n);
                break;
            }
            case Shape.Chip: Chip(p, size * Mathf.Clamp01((1 - u) * 4), color); break;
        }
    }

    void Quad(int n) { bi.Add(n); bi.Add(n + 1); bi.Add(n + 2); bi.Add(n); bi.Add(n + 2); bi.Add(n + 3); }

    /// <summary>平たい三角柱の破片。</summary>
    void Chip(in Piece p, float size, Color32 color)
    {
        var q = Quaternion.AngleAxis(p.Angle, p.Axis);
        Vector3 a = q * new Vector3(size, 0, 0), b = q * new Vector3(-size * 0.6f, 0, size * 0.8f), c = q * new Vector3(-size * 0.5f, 0, -size * 0.9f), h = q * new Vector3(0, size * 0.3f, 0);
        var at = p.Position;
        Face(at + a + h, at + b + h, at + c + h); Face(at + a - h, at + c - h, at + b - h);
        foreach (var (s, e) in (ReadOnlySpan<(Vector3, Vector3)>)[(a, b), (b, c), (c, a)]) { Face(at + s + h, at + s - h, at + e + h); Face(at + e + h, at + s - h, at + e - h); }

        void Face(Vector3 x, Vector3 y, Vector3 z)
        {
            var n = Vector3.Cross(y - x, z - x).normalized;
            si.Add(sv.Count); si.Add(sv.Count + 1); si.Add(sv.Count + 2);
            sv.Add(x); sv.Add(y); sv.Add(z);
            for (var i = 0; i < 3; i++) { sn.Add(n); sc.Add(color); }
        }
    }

}
