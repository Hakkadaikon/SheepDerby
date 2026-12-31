using System;
using System.Collections.Generic;
using UnityEngine;

namespace SheepDerby.Editor.Characters;

/// <summary>
/// 素体1つに合わせて前掛け・手ぬぐい・眼鏡を作り、髪やひげの生える範囲を決める。
/// 表面へ投影して作るので、体型が変わってもそのまま合う。
/// </summary>
public sealed partial class Tailor
{
    readonly SourceHuman h;
    readonly List<Vtx[]> body;
    readonly Vector3 eyeL, neck, mouth, headTop;

    public Tailor(SourceHuman human)
    {
        h = human;
        body = h.Groups["body"];
        eyeL = h.Joint("joint-l-eye");
        neck = h.Joint("joint-neck");
        mouth = eyeL + Vector3.down * 0.074f; // joint-mouth は口の中にあるので、唇の合わせ目を直接指定する
        foreach (var t in body) foreach (var v in t) if (v.P.y > headTop.y) headTop = v.P;
    }

    public float Height => headTop.y;

    // ---- 目印になる寸法 ----

    /// <summary>関節の高さを基準に、標準体型での高さ（骨盤0.056〜頭0.697）を実寸へ写す。</summary>
    float Y(float v)
    {
        ReadOnlySpan<(float, string)> map = [(-0.749f, "joint-l-ankle"), (-0.343f, "joint-l-knee"), (0.056f, "joint-pelvis"), (0.1357f, "joint-spine-4"),
            (0.202f, "joint-spine-3"), (0.277f, "joint-spine-2"), (0.5248f, "joint-l-clavicle"), (0.596f, "joint-neck"), (0.697f, "joint-head")];
        for (var i = 1; i < map.Length; i++)
            if (v <= map[i].Item1 || i == map.Length - 1)
                return Mathf.LerpUnclamped(h.Joint(map[i - 1].Item2).y, h.Joint(map[i].Item2).y, (v - map[i - 1].Item1) / (map[i].Item1 - map[i - 1].Item1));
        return 0;
    }

    float BeltY => Y(0.095f);
    /// <summary>腰の帯の高さ。</summary>
    public float Belt => BeltY;

    static void ClothUv(List<Vtx[]> cloth)
    {
        foreach (var t in cloth) // 布目の大きさを全身で揃える
            for (var i = 0; i < 3; i++) t[i].Uv = new Vector2(t[i].P.x + t[i].P.z * 0.7f, t[i].P.y + t[i].P.z * 0.4f) * 4;
    }

    /// <summary>格子状の点を面でつなぐ。</summary>
    static void Sheet(IReadOnlyList<Vtx[]> rows, List<Vtx[]> result, bool flip)
    {
        for (var i = 0; i + 1 < rows.Count; i++)
            for (var j = 0; j + 1 < rows[i].Length; j++)
            {
                Vtx a = rows[i][j], b = rows[i + 1][j], c = rows[i][j + 1], d = rows[i + 1][j + 1];
                result.Add(flip ? [a, b, c] : [a, c, b]);
                result.Add(flip ? [c, b, d] : [c, d, b]);
            }
    }

    // ---- 前掛け ----

    public List<Vtx[]> Apron(List<Vtx[]> shirt, List<Vtx[]> pants)
    {
        var skirt = Surface.Deform(h.Groups["helper-skirt"], v => v.P + new Vector3(v.P.x, 0, v.P.z - h.Joint("joint-pelvis").z).normalized * 0.018f);
        List<Vtx[]> under = [.. shirt, .. pants, .. skirt];
        var z = h.Joint("joint-spine-4").z;
        float top = Y(0.43f), waist = BeltY + 0.01f, hem = Y(-0.13f);
        const int rowsCount = 44, columns = 28;

        // 角度と高さの格子を、体の表面へ外から投影する
        var radius = new float[rowsCount + 1, columns + 1];
        var weights = new BoneWeight[rowsCount + 1, columns + 1];
        float HeightOf(int i) => Mathf.Lerp(top, hem, i / (float)rowsCount);
        float AngleOf(int i, int j)
        {
            var y = HeightOf(i);
            var half = y > waist ? Mathf.Lerp(82, 42, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(waist, Y(0.34f), y))) : 82;
            return Mathf.Lerp(-half, half, j / (float)columns);
        }
        for (var i = 0; i <= rowsCount; i++)
            for (var j = 0; j <= columns; j++)
            {
                var a = AngleOf(i, j) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var origin = new Vector3(0, HeightOf(i), z) + d * 0.6f;
                if (!Surface.Raycast(under, origin, -d, out var hit)) { radius[i, j] = i > 0 ? radius[i - 1, j] : 0.14f; weights[i, j] = i > 0 ? weights[i - 1, j] : default; continue; }
                radius[i, j] = (hit.P - new Vector3(0, hit.P.y, z)).magnitude + 0.012f;
                weights[i, j] = hit.W;
            }
        // シャツと腰下で骨の割り当てが違うので、段差で裂けないようならす
        for (var pass = 0; pass < 5; pass++)
        {
            var before = (BoneWeight[,])weights.Clone();
            for (var i = 1; i < rowsCount; i++)
                for (var j = 1; j < columns; j++)
                    weights[i, j] = Vtx.Blend((before[i, j], 0.2f), (before[i - 1, j], 0.25f), (before[i + 1, j], 0.25f), (before[i, j - 1], 0.15f), (before[i, j + 1], 0.15f));
        }
        // 布は出っ張りの間を渡るので、周りより凹んだ所を持ち上げる
        for (var pass = 0; pass < 24; pass++)
            for (var i = 1; i < rowsCount; i++)
                for (var j = 1; j < columns; j++)
                    radius[i, j] = Mathf.Max(radius[i, j], (radius[i - 1, j] + radius[i + 1, j] + radius[i, j - 1] + radius[i, j + 1]) / 4);

        Vtx At(int i, int j, float lift)
        {
            var a = AngleOf(i, j) * Mathf.Deg2Rad;
            var y = HeightOf(i);
            var down = Mathf.InverseLerp(waist, hem, y);
            var r = radius[i, j] + lift + 0.012f * Mathf.Exp(-Mathf.Pow((y - waist) / 0.10f, 2)) + down * (0.022f + Mathf.Sin(a * 6 + 1) * 0.007f);
            return new Vtx { P = new Vector3(Mathf.Sin(a) * r, y, z + Mathf.Cos(a) * r), W = weights[i, j] };
        }
        List<Vtx[]> result = [];
        List<Vtx[]> Panel(int i0, int i1, int j0, int j1, float lift)
        {
            List<Vtx[]> rows = [];
            for (var i = i0; i <= i1; i++)
            {
                var row = new Vtx[j1 - j0 + 1];
                for (var j = j0; j <= j1; j++) row[j - j0] = At(i, j, lift);
                rows.Add(row);
            }
            return rows;
        }
        Sheet(Panel(0, rowsCount, 0, columns, 0), result, flip: true);
        // 大きな前ポケット。真ん中の縫い目で2つに分かれる
        Sheet(Panel(27, 38, 7, 13, 0.008f), result, flip: true);
        Sheet(Panel(27, 38, 15, 21, 0.008f), result, flip: true);

        var fabric = Surface.SmoothNormals(result);
        // 首ひも
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            ReadOnlySpan<(float, float)> keys = [(180, 0.612f), (150, 0.610f), (118, 0.608f), (92, 0.603f), (68, 0.578f), (50, 0.52f), (42, 0.46f), (39, 0.415f)];
            List<(float, float)> path = [];
            for (var i = 0; i <= 48; i++)
            {
                var f = i / 48f * (keys.Length - 1);
                var k = Mathf.Min((int)f, keys.Length - 2);
                path.Add((side * Mathf.Lerp(keys[k].Item1, keys[k + 1].Item1, f - k), Y(Mathf.Lerp(keys[k].Item2, keys[k + 1].Item2, f - k))));
            }
            fabric.AddRange(Ribbon([.. shirt, .. body], path, new Vector2(0, neck.z - 0.005f), 0.034f, 0.016f, nearNeck: true));
        }
        // 腰ひもと、背中の蝶結び
        List<(float, float)> tie = [];
        for (var i = 0; i <= 48; i++) tie.Add((Mathf.Lerp(78, 282, i / 48f), waist));
        fabric.AddRange(Ribbon(under, tie, new Vector2(0, z), 0.036f, 0.010f, nearNeck: false));
        if (Surface.Raycast(under, new Vector3(0, waist, z - 0.6f), Vector3.forward, out var knot))
            foreach (var (angle, length) in (ReadOnlySpan<(float, float)>)[(62, 0.10f), (-62, 0.10f), (158, 0.17f), (-158, 0.17f)])
                fabric.AddRange(Loop(knot, angle, length));
        ClothUv(fabric);
        return fabric;
    }

    /// <summary>結び目から垂れるひも1本。</summary>
    static List<Vtx[]> Loop(Vtx knot, float angle, float length)
    {
        List<Vtx[]> rows = [], result = [];
        Vector3 along = Quaternion.Euler(0, 0, angle) * Vector3.up, across = Vector3.Cross(along, Vector3.forward);
        for (var i = 0; i <= 6; i++)
        {
            var t = i / 6f;
            var c = knot.P + Vector3.back * (0.014f + Mathf.Sin(t * Mathf.PI) * 0.018f) + along * (length * t);
            var w = 0.008f + 0.013f * Mathf.Sin(Mathf.Min(t * 1.4f, 1) * Mathf.PI * 0.5f);
            rows.Add([new() { P = c - across * w, W = knot.W }, new() { P = c + across * w, W = knot.W }]);
        }
        Sheet(rows, result, flip: false);
        return Surface.SmoothNormals(result);
    }

    /// <summary>表面に沿わせた帯状の布。path は軸まわりの角度（0が正面）と高さ。</summary>
    static List<Vtx[]> Ribbon(List<Vtx[]> surface, List<(float deg, float y)> path, Vector2 axis, float width, float thickness, bool nearNeck)
    {
        ReadOnlySpan<float> across = [-0.5f, -0.42f, 0f, 0.42f, 0.5f], lift = [-0.2f, 1, 1.05f, 1, -0.2f];
        List<Vtx[]> rows = [];
        Vtx Project(float deg, float y)
        {
            var d = new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0, Mathf.Cos(deg * Mathf.Deg2Rad));
            // 首の横では肩に当たらない距離から内向きに撃つ
            var from = nearNeck ? Mathf.Lerp(0.30f, 0.112f, Mathf.InverseLerp(24, 52, Mathf.Abs(Mathf.DeltaAngle(0, deg)))) : 0.5f;
            return Surface.Raycast(surface, new Vector3(axis.x, y, axis.y) + d * from, -d, out var hit) ? hit : default;
        }
        for (var i = 0; i < path.Count; i++)
        {
            var c = Project(path[i].deg, path[i].y);
            if (c.P == Vector3.zero) continue;
            int a = Mathf.Max(0, i - 1), b = Mathf.Min(path.Count - 1, i + 1);
            var radius = Mathf.Max(0.03f, new Vector2(c.P.x - axis.x, c.P.z - axis.y).magnitude);
            var tangent = new Vector2((path[b].deg - path[a].deg) * Mathf.Deg2Rad * radius, path[b].y - path[a].y).normalized;
            var w = new Vector2(-tangent.y, tangent.x) * width;
            var row = new Vtx[across.Length];
            for (var j = 0; j < across.Length; j++)
            {
                var hit = Project(path[i].deg + w.x * across[j] / radius * Mathf.Rad2Deg, path[i].y + w.y * across[j]);
                if (hit.P == Vector3.zero || (hit.P - c.P).magnitude > width * 1.5f) hit = c with { P = c.P + Vector3.up * (w.y * across[j]) };
                var outward = new Vector3(hit.P.x - axis.x, 0, hit.P.z - axis.y).normalized;
                hit.P += Vector3.Slerp(hit.N, outward, 0.5f) * (lift[j] * thickness);
                row[j] = hit;
            }
            rows.Add(row);
        }
        // 投影が飛んだ所をならして、帯がぎざぎざになるのを防ぐ
        for (var pass = 0; pass < 6; pass++)
        {
            var before = rows.ConvertAll(row => Array.ConvertAll(row, v => v.P));
            for (var i = 1; i + 1 < rows.Count; i++)
                for (var j = 0; j < across.Length; j++) rows[i][j].P = (before[i - 1][j] + before[i][j] * 2 + before[i + 1][j]) / 4;
        }
        List<Vtx[]> result = [];
        for (var i = 0; i + 1 < rows.Count; i++)
        {
            var mid = rows[i][2].P;
            var outward = mid - new Vector3(axis.x, mid.y, axis.y);
            var flip = Vector3.Dot(Vector3.Cross(rows[i + 1][2].P - mid, rows[i][3].P - mid), outward) > 0;
            Sheet([rows[i], rows[i + 1]], result, flip);
        }
        return Surface.SmoothNormals(result);
    }

    // ---- 頭 ----

    /// <summary>髪の生える範囲。正が髪。</summary>
    public float HairMask(Vector3 p)
    {
        float x = Mathf.Abs(p.x), y = p.y - eyeL.y, z = p.z - eyeL.z;
        var hairline = 0.060f + 0.012f * Mathf.SmoothStep(0, 1, x / 0.045f);
        var top = Mathf.Min(y - hairline, -0.004f - z + (y - hairline) * 1.2f);
        var sides = Mathf.Min(y - 0.012f, -0.062f - z);  // もみあげより後ろ
        var nape = Mathf.Min(y + 0.056f, -0.118f - z);   // 耳の後ろ〜うなじ
        return Mathf.Max(top, Mathf.Max(sides, nape));
    }

    List<Vtx[]> Shell(Func<Vector3, float> mask, float edge, Func<Vector3, float> height)
    {
        var fine = Surface.Subdivide(Surface.Clip(body, v => v.P.y - (eyeL.y - 0.10f)));
        var shell = Surface.SmoothNormals(Surface.Deform(Surface.Clip(fine, v => mask(v.P) + 0.0004f), v =>
            v.P + v.N * (-0.0008f + Mathf.SmoothStep(0, 1, Mathf.Clamp01(mask(v.P) / edge)) * height(v.P))));
        foreach (var t in shell)
            for (var i = 0; i < 3; i++) t[i].Uv = new Vector2((t[i].P.x + t[i].P.z * 0.3f) * 9, (t[i].P.y - t[i].P.z) * 3);
        return shell;
    }

    static float Tuft(Vector3 p, float sx, float sz) => Mathf.PerlinNoise(p.x * sx + 9, p.z * sz + p.y * 34 + 4) - 0.5f;

    /// <summary>口を開けたときに見える前歯と舌。下の歯と舌は、顎と一緒に下がる。素体のままだと上の歯が唇に隠れるので、少し下げる。</summary>
    public List<Vtx[]> Teeth() => [.. OnHead("helper-upper-teeth", -0.0065f, 0.068f), .. OnHead("helper-lower-teeth", -0.005f, 0.068f)];
    public List<Vtx[]> Tongue() => OnHead("helper-tongue", 0, -1);

    /// <summary>頭のてっぺんの、禿げる範囲。正が禿げる側。</summary>
    public float Crown(Vector3 p) => p.y - eyeL.y - 0.056f - (eyeL.z - 0.05f - p.z) * 0.10f + Tuft(p, 80, 40) * 0.012f;

    /// <summary>帽子のふちより上か。正が上。</summary>
    public float UnderHat(Vector3 p) => p.y - eyeL.y - 0.050f + (eyeL.z - p.z) * 0.12f;

    /// <summary>ひげの生える濃さ（0〜1）。鼻の下・顎・頬の下側。唇と首の下のほうには生えない。</summary>
    public (float Lip, float Jaw) Beard(Vector3 p)
    {
        float x = Mathf.Abs(p.x), y = p.y - eyeL.y, z = p.z - eyeL.z, my = p.y - mouth.y;
        static float Ramp(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));
        var lips = 1 - Mathf.Clamp01((1.15f - Mathf.Sqrt(x * x / (0.027f * 0.027f) + my * my / (0.0095f * 0.0095f))) * 4);
        var lip = Ramp(0.031f, 0.022f, x) * Ramp(0.021f, 0.016f, my) * Ramp(-0.004f, 0.004f, my) * lips * Ramp(-0.02f, 0, z);
        // 頬の上の縁は、口元からもみあげへ向かって上がる
        var line = Mathf.Lerp(-0.066f, -0.030f, Mathf.InverseLerp(0.030f, 0.070f, x) * Mathf.InverseLerp(0.01f, -0.07f, z));
        var jaw = Ramp(line + 0.006f, line - 0.010f, y) * Ramp(-0.165f, -0.135f, y) * Ramp(-0.100f, -0.080f, z) * lips * (x < 0.030f && my > -0.004f ? 0 : 1);
        return (lip, jaw);
    }

    static Vector3 Center(Vtx[] t) => (t[0].P + t[1].P + t[2].P) / 3;

    /// <param name="front">顎の付け根からこれより前だけを残す</param>
    List<Vtx[]> OnHead(string group, float lift, float front)
    {
        var weight = new BoneWeight { boneIndex0 = h.BoneNames.IndexOf("head"), weight0 = 1 };
        return h.Groups[group].FindAll(t => Center(t).z > h.JawHinge.z + front).ConvertAll(t => System.Array.ConvertAll(t, v => { (v.W, v.P.y) = (weight, v.P.y + lift); return v; }));
    }

    /// <summary>顔に沿って回り込む形。鼻の所だけ下の縁を上げる。</summary>
    public List<Vtx[]> Sunglasses()
    {
        var weight = new BoneWeight { boneIndex0 = h.BoneNames.IndexOf("head"), weight0 = 1 };
        List<Vtx[]> rows = [], result = [];
        const int steps = 48;
        for (var i = 0; i <= steps; i++)
        {
            var x = Mathf.Lerp(-1, 1, i / (float)steps);
            var ax = Mathf.Abs(x);
            // 正面のレンズから、こめかみで折れて耳へ
            var front = Mathf.Min(ax / 0.62f, 1);
            var temple = Mathf.InverseLerp(0.62f, 1, ax);
            var px = Mathf.Sign(x) * (front * 0.070f + temple * 0.007f);
            var pz = eyeL.z + 0.030f - 0.022f * front * front - temple * 0.100f;
            var upper = eyeL.y + 0.017f - 0.002f * front;
            var lens = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.05f, 0.17f, ax)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.50f, 0.68f, ax)));
            var lower = upper - Mathf.Lerp(0.008f, 0.037f, lens);
            var row = new Vtx[5];
            ReadOnlySpan<(float y, float o)> ring = [(0, 0), (0, 0.004f), (1, 0.004f), (1, 0), (0, 0)];
            var outward = new Vector3(px * 6, 0, Mathf.Lerp(1, 0.05f, temple)).normalized;
            for (var j = 0; j < 5; j++) row[j] = new Vtx { P = new Vector3(px, Mathf.Lerp(upper, lower, ring[j].y), pz) + outward * ring[j].o, W = weight };
            rows.Add(row);
        }
        Sheet(rows, result, flip: false);
        foreach (var t in result) // 角を立てる
        {
            var n = Surface.Unit(Vector3.Cross(t[1].P - t[0].P, t[2].P - t[0].P), Vector3.forward);
            for (var i = 0; i < 3; i++) t[i].N = n;
        }
        return result;
    }

}
