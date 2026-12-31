using System;
using System.Collections.Generic;
using UnityEngine;

namespace SheepDerby.Editor.Characters;

/// <summary>
/// 素体1つに合わせて服・髪・小物を仕立てる。布は素体の表面を切り出して膨らませ、
/// 帯や前掛けは表面へ投影して作るので、体型が変わってもそのまま合う。
/// </summary>
public sealed partial class Tailor
{
    readonly SourceHuman h;
    readonly List<Vtx[]> body, tights;
    readonly Vector3 eyeL, neck, mouth, headTop;
    readonly float forearm, armInside;

    public Tailor(SourceHuman human)
    {
        h = human;
        body = h.Groups["body"];
        tights = Surface.Subdivide(h.Groups["helper-tights"]);
        eyeL = h.Joint("joint-l-eye");
        neck = h.Joint("joint-neck");
        mouth = eyeL + Vector3.down * 0.074f; // joint-mouth は口の中にあるので、唇の合わせ目を直接指定する
        forearm = (h.Joint("joint-l-hand") - h.Joint("joint-l-elbow")).magnitude;
        foreach (var t in body) foreach (var v in t) if (v.P.y > headTop.y) headTop = v.P;
        armInside = ArmInside() + 0.018f;
    }

    /// <summary>上腕の軸から、胴の側の表面までの太さ。</summary>
    float ArmInside()
    {
        Vector3 s = h.Joint("joint-l-shoulder"), e = h.Joint("joint-l-elbow"), axis = (e - s).normalized;
        var inward = Vector3.Cross(axis, Vector3.forward).normalized;
        if (inward.x * s.x > 0) inward = -inward;
        var widest = 0.05f;
        foreach (var t in (ReadOnlySpan<float>)[0.40f, 0.50f, 0.60f])
            foreach (var z in (ReadOnlySpan<float>)[-0.02f, 0, 0.02f])
                if (Surface.Raycast(body, Vector3.Lerp(s, e, t) + Vector3.forward * z, inward, out var hit)) widest = Mathf.Max(widest, Vector3.Dot(hit.P - s, inward));
        return Mathf.Min(widest, 0.10f);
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

    string Side(Vector3 p) => Mathf.Sign(p.x) == Mathf.Sign(eyeL.x) ? "l" : "r";

    /// <summary>腕に沿った位置。0=肩、1=肘、2=手首。腕以外（胴の側）は負。</summary>
    float Arm(Vector3 p)
    {
        var side = Side(p);
        Vector3 s = h.Joint($"joint-{side}-shoulder"), e = h.Joint($"joint-{side}-elbow"), w = h.Joint($"joint-{side}-hand");
        float upper = Vector3.Dot(p - s, (e - s).normalized) / (e - s).magnitude, lower = Vector3.Dot(p - e, (w - e).normalized) / forearm;
        if (Mathf.Abs(p.x) < Mathf.Abs(s.x) - 0.03f) return -1;
        // 恰幅のいい体型では脇腹も肩より外へ出る。腕の軸から遠ければ胴とみなす
        var nearest = Mathf.Min((p - Vector3.Lerp(s, e, upper)).sqrMagnitude, (p - Vector3.LerpUnclamped(e, w, Mathf.Clamp(lower, 0, 2))).sqrMagnitude);
        if (nearest > 0.115f * 0.115f) return -1;
        return lower > 0 ? 1 + lower : Mathf.Min(upper, 1);
    }

    static float Fold(Vector3 p, float scale) => (Mathf.PerlinNoise(p.x * scale + 7.3f, p.y * scale * 0.55f + p.z * scale + 3.1f) - 0.5f) * 2;
    static float Ridge(Vector3 p, float scale) => 1 - Mathf.Abs(Fold(p, scale)) * 2;

    static Vector3 Radial(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out float t)
    {
        var t1 = Mathf.Clamp01(Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        var t2 = Mathf.Clamp(Vector3.Dot(p - b, c - b) / (c - b).sqrMagnitude, 0, 1.2f);
        Vector3 q1 = Vector3.Lerp(a, b, t1), q2 = Vector3.LerpUnclamped(b, c, t2);
        var second = (p - q2).sqrMagnitude < (p - q1).sqrMagnitude;
        t = second ? 1 + t2 : t1;
        return p - (second ? q2 : q1);
    }

    /// <summary>襟ぐり。正で肌が見える側。front は前の一番低い所、width は肩の幅。</summary>
    float NeckOpening(Vector3 p, float front, float width)
    {
        var x = Mathf.Abs(p.x);
        var t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(neck.z - 0.02f, neck.z + 0.055f, p.z));
        var low = Mathf.Min(Y(front) + x * x * (Y(0.575f) - Y(front)) / (width * width), Y(0.60f));
        return Mathf.Min(p.y - Mathf.Lerp(Y(0.598f), low, t), width + 0.028f - x);
    }

    static void ClothUv(List<Vtx[]> cloth)
    {
        foreach (var t in cloth) // 布目の大きさを全身で揃える
            for (var i = 0; i < 3; i++) t[i].Uv = new Vector2(t[i].P.x + t[i].P.z * 0.7f, t[i].P.y + t[i].P.z * 0.4f) * 4;
    }

    // ---- 肌（服から出る所だけ） ----

    /// <param name="sleeve">袖口の位置（Arm の値）。0 未満なら袖なし</param>
    public List<Vtx[]> Skin(float sleeve, float front, float width) => Surface.Clip(body, v =>
    {
        var arm = Arm(v.P);
        var sleeved = (arm - (sleeve - 0.22f)) * forearm;
        var bare = sleeve >= 0 ? arm < 0 ? -1 : sleeved : Mathf.Abs(v.P.x) > 0.27f ? 1 : ArmHole(v.P) + 0.03f; // 下ろした腕は胴より低い
        return Mathf.Max(NeckOpening(v.P, front, width) + 0.035f, bare);
    });

    /// <summary>タンクトップの脇のくり。正で肌が見える側。</summary>
    float ArmHole(Vector3 p)
    {
        // 肩ひもの縁から、腕の内側に沿って斜めに下りる1本の線。恰幅のいい体型でも、布が腕に残らない
        Vector3 s = h.Joint("joint-l-shoulder"), e = h.Joint("joint-l-elbow");
        var axis = new Vector2(Mathf.Abs(e.x) - Mathf.Abs(s.x), s.y - e.y).normalized;
        var along = (axis.x * (s.y - p.y) - armInside) / axis.y;
        return Mathf.Abs(p.x) - Mathf.Abs(s.x) - Mathf.Max(along, -0.078f);
    }

    // ---- 上着 ----

    public List<Vtx[]> TShirt()
    {
        var cloth = Surface.Clip(tights, v => v.P.y - Y(0.012f) + (Mathf.Abs(v.P.x) > 0.27f ? 1 : 0));
        cloth = Surface.Clip(cloth, v => (0.62f - Arm(v.P)) * forearm);
        cloth = Surface.Clip(cloth, v => -NeckOpening(v.P, 0.528f, 0.082f));
        return Finish(HangFromHips(Surface.Deform(cloth, v => Sleeve(v, Torso(v, 0.013f, 0.010f), 0.062f, 0.070f)), sleeved: true));
    }

    public List<Vtx[]> Tank()
    {
        // 裾は脚の付け根より上で止め、踏み込んだ太ももが突き抜けないようにする
        var cloth = Surface.Clip(tights, v => Mathf.Min(v.P.y - Y(0.045f), 0.30f - Mathf.Abs(v.P.x)));
        cloth = Surface.Clip(cloth, v => -ArmHole(v.P));
        cloth = Surface.Clip(cloth, v => -NeckOpening(v.P, 0.44f, 0.095f));
        return Finish(HangFromHips(Surface.Deform(cloth, v => Torso(v, 0.007f, 0.004f, Y(0.045f), 0.026f))));
    }

    /// <summary>上着の下に着る肌着。裾をズボンに入れ、上着から突き抜けないよう薄くする。</summary>
    public List<Vtx[]> Inner()
    {
        var cloth = Surface.Clip(tights, v => Mathf.Min(v.P.y - (BeltY - 0.015f), 0.30f - Mathf.Abs(v.P.x)));
        cloth = Surface.Clip(cloth, v => -ArmHole(v.P));
        cloth = Surface.Clip(cloth, v => -NeckOpening(v.P, 0.44f, 0.095f));
        return Finish(Surface.Deform(cloth, v => v.P + v.N * 0.003f)); // 骨の重みは上着・ズボンと同じままにして、動いても前後が入れ替わらないようにする
    }

    /// <summary>裾が太ももに引っ張られてレオタードのようにならないよう、脚の重みを骨盤へ、上腕の重みを鎖骨へ移す（袖のある服は上腕を残す）。</summary>
    List<Vtx[]> HangFromHips(List<Vtx[]> cloth, bool sleeved = false)
    {
        int armL = h.BoneNames.IndexOf("upperarm_l"), armR = h.BoneNames.IndexOf("upperarm_r"), collarL = h.BoneNames.IndexOf("clavicle_l"), collarR = h.BoneNames.IndexOf("clavicle_r");
        int pelvis = h.BoneNames.IndexOf("pelvis"), l = h.BoneNames.IndexOf("thigh_l"), r = h.BoneNames.IndexOf("thigh_r");
        int Map(int bone) => bone == l || bone == r ? pelvis : sleeved ? bone : bone == armL ? collarL : bone == armR ? collarR : bone;
        foreach (var t in cloth)
            for (var i = 0; i < 3; i++)
            {
                var w = t[i].W;
                (w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3) = (Map(w.boneIndex0), Map(w.boneIndex1), Map(w.boneIndex2), Map(w.boneIndex3));
                t[i].W = w;
            }
        return cloth;
    }

    Vector3 Torso(Vtx v, float thickness, float slack) => Torso(v, thickness, slack, Y(0.012f), 0.020f);

    Vector3 Torso(Vtx v, float thickness, float slack, float low, float flare)
    {
        var blouse = Mathf.Exp(-Mathf.Pow((v.P.y - BeltY - 0.06f) / 0.07f, 2)) * slack;
        var hem = Mathf.InverseLerp(BeltY + 0.03f, low, v.P.y) * flare; // 裾はズボンの外に出す
        return v.P + v.N * (thickness + blouse + hem + Fold(v.P, 11) * 0.003f + Ridge(v.P, 7) * 0.002f);
    }

    Vector3 Sleeve(Vtx v, Vector3 torso, float top, float cuff)
    {
        var side = Side(v.P);
        Vector3 s = h.Joint($"joint-{side}-shoulder"), e = h.Joint($"joint-{side}-elbow"), w = h.Joint($"joint-{side}-hand");
        var blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Mathf.Abs(s.x) - 0.01f, Mathf.Abs(s.x) + 0.1f, Mathf.Abs(v.P.x)));
        if (blend <= 0) return torso;
        var radial = Radial(v.P, s, e, w, out var t);
        var r = radial.normalized * (Mathf.Max(radial.magnitude * 1.12f, Mathf.Lerp(top, cuff, t)) + 0.006f + Ridge(v.P, 13) * 0.003f + Fold(v.P, 19) * 0.002f);
        return Vector3.Lerp(torso, v.P - radial + r, blend);
    }

    static List<Vtx[]> Finish(List<Vtx[]> cloth)
    {
        ClothUv(cloth);
        return Surface.SmoothNormals(cloth);
    }

    /// <summary>特攻服。前を開けて着るので、胸元から裾まで中央を切り開く。</summary>
    public List<Vtx[]> LongCoat()
    {
        var hem = Y(-0.36f);
        float Open(Vector3 p) // 前の開き。正が開いた側
        {
            if (p.z < neck.z + 0.01f) return -1;
            var half = p.y > BeltY ? Mathf.Lerp(0.055f, 0.092f, Mathf.InverseLerp(BeltY, Y(0.56f), p.y)) : Mathf.Lerp(0.055f, 0.115f, Mathf.InverseLerp(BeltY, hem, p.y));
            return half - Mathf.Abs(p.x);
        }
        var upper = Surface.Clip(tights, v => v.P.y - (BeltY - 0.015f) + (Mathf.Abs(v.P.x) > 0.27f ? 1 : 0));
        upper = Surface.Clip(upper, v => (1.90f - Arm(v.P)) * forearm);
        upper = Surface.Clip(upper, v => -Mathf.Max(NeckOpening(v.P, 0.50f, 0.085f), Open(v.P)));
        upper = Surface.Deform(upper, v => Sleeve(v, Torso(v, 0.026f, 0.012f), 0.074f, 0.080f));

        var pelvis = h.Joint("joint-pelvis");
        var skirt = Surface.Clip(Surface.Subdivide(h.Groups["helper-skirt"]), v => Mathf.Min(v.P.y - hem, BeltY + 0.02f - v.P.y));
        skirt = Surface.Clip(skirt, v => -Open(v.P));
        skirt = Surface.Deform(skirt, v =>
        {
            var down = Mathf.InverseLerp(BeltY, hem, v.P.y);
            var radial = new Vector3(v.P.x, 0, v.P.z - pelvis.z).normalized;
            var wave = Mathf.Sin(Mathf.Atan2(radial.x, radial.z) * 8 + 0.7f) * 0.014f * down;
            return v.P + radial * (0.024f + 0.055f * down + wave + Fold(v.P, 14) * 0.004f);
        });
        List<Vtx[]> coat = [.. upper, .. skirt];
        coat.AddRange(Collar());
        return Finish(coat);
    }

    /// <summary>首を囲む立ち襟。首の太さを軸から外へ測り、角度方向にならして滑らかな筒にする。</summary>
    List<Vtx[]> Collar()
    {
        const int steps = 40, height = 4;
        var axis = new Vector2(0, neck.z - 0.005f);
        List<Vtx[]> rows = [], result = [];
        var radius = new float[steps + 1];
        var weights = new BoneWeight[steps + 1];
        float Angle(int i) => Mathf.Lerp(42, 318, i / (float)steps) * Mathf.Deg2Rad;
        float Base(int i) => Y(0.590f) - 0.050f * Mathf.InverseLerp(130, 42, Mathf.Abs(Mathf.DeltaAngle(0, Angle(i) * Mathf.Rad2Deg)));
        for (var i = 0; i <= steps; i++)
        {
            var d = new Vector3(Mathf.Sin(Angle(i)), 0, Mathf.Cos(Angle(i)));
            var found = Surface.Raycast(body, new Vector3(axis.x, Base(i) + 0.035f, axis.y), d, out var hit);
            radius[i] = found ? Mathf.Clamp(new Vector2(hit.P.x - axis.x, hit.P.z - axis.y).magnitude, 0.05f, 0.095f) : 0.07f;
            weights[i] = found ? hit.W : i > 0 ? weights[i - 1] : default;
        }
        for (var pass = 0; pass < 6; pass++)
            for (var i = 1; i < steps; i++) radius[i] = (radius[i - 1] + radius[i] * 2 + radius[i + 1]) / 4;
        for (var i = 0; i <= steps; i++)
        {
            var d = new Vector3(Mathf.Sin(Angle(i)), 0, Mathf.Cos(Angle(i)));
            var row = new Vtx[height + 1];
            for (var j = 0; j <= height; j++)
            {
                var t = j / (float)height; // 下は身頃に埋め、上へ行くほど少し開く
                var r = radius[i] + Mathf.Lerp(0.030f, 0.020f, Mathf.Min(1, t * 2)) + 0.010f * t * t;
                row[j] = new Vtx { P = new Vector3(axis.x, Base(i) - 0.012f + 0.058f * t, axis.y) + d * r, W = weights[i] };
            }
            rows.Add(row);
        }
        Sheet(rows, result, flip: true);
        return Surface.SmoothNormals(result);
    }

    // ---- ズボン・靴 ----

    public List<Vtx[]> Pants()
    {
        var hem = h.Joint("joint-l-ankle").y - 0.005f;
        var legs = Surface.Clip(tights, v => Mathf.Min(BeltY + 0.012f - v.P.y, 0.27f - Mathf.Abs(v.P.x)));
        legs = Surface.Clip(legs, v => v.P.y - hem);
        return Finish(Surface.Deform(legs, v =>
        {
            var side = Side(v.P);
            Vector3 hip = h.Joint($"joint-{side}-upper-leg"), k = h.Joint($"joint-{side}-knee"), a = h.Joint($"joint-{side}-ankle");
            var radial = Radial(v.P, hip, k, a, out var t);
            var blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(hip.y - 0.03f, hip.y - 0.2f, v.P.y));
            // 膝から下はふくらはぎの形を拾わず、まっすぐ落ちる筒にする
            var tube = Mathf.Lerp(0.084f, 0.074f, Mathf.InverseLerp(0.7f, 1.95f, t)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 0.95f, t));
            var leg = v.P - radial + radial.normalized * (Mathf.Max(radial.magnitude * 1.08f, tube) + 0.005f + Ridge(v.P, 11) * 0.003f + Fold(v.P, 17) * 0.003f);
            var result = Vector3.Lerp(v.P + v.N * 0.007f, leg, blend);
            // 膨らませた内腿が反対側の脚に食い込まないようにする
            if (Mathf.Abs(v.P.x) > 0.002f && result.x * v.P.x < 0) result.x = 0;
            return result;
        }));
    }

    public List<Vtx[]> Shoes()
    {
        List<Vtx[]> result = [];
        foreach (var side in (ReadOnlySpan<string>)["l", "r"])
        {
            Vector3 ankle = h.Joint($"joint-{side}-ankle"), ball = h.Joint($"joint-{side}-foot-1"), toe = h.Joint($"joint-{side}-toe-2-4");
            toe.z += 0.022f;
            int foot = h.BoneNames.IndexOf($"foot_{side}"), tip = h.BoneNames.IndexOf($"ball_{side}");
            var heel = ankle.z - 0.066f;
            // (前後の位置, 半幅, 上の高さ)
            ReadOnlySpan<(float z, float w, float top)> sections = [(heel, 0.0003f, 0.050f), (heel + 0.008f, 0.030f, 0.085f), (heel + 0.035f, 0.041f, 0.108f), (ankle.z + 0.012f, 0.043f, 0.114f), (ankle.z + 0.045f, 0.045f, 0.104f),
                (Mathf.Lerp(ankle.z, ball.z, 0.72f), 0.049f, 0.078f), (ball.z + 0.012f, 0.053f, 0.062f), (Mathf.Lerp(ball.z, toe.z, 0.62f), 0.049f, 0.052f), (toe.z - 0.008f, 0.030f, 0.043f), (toe.z, 0.0003f, 0.026f)];
            const int around = 20;
            var rows = new Vtx[sections.Length][];
            for (var i = 0; i < sections.Length; i++)
            {
                var (z, w, top) = sections[i];
                var x = Mathf.LerpUnclamped(ankle.x, Mathf.Lerp(ball.x, toe.x, 0.5f), Mathf.InverseLerp(ankle.z, toe.z, z));
                var weight = new BoneWeight { boneIndex0 = foot, boneIndex1 = tip, weight1 = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ball.z - 0.015f, ball.z + 0.03f, z)) };
                weight.weight0 = 1 - weight.weight1;
                rows[i] = new Vtx[around + 1];
                for (var j = 0; j <= around; j++)
                {
                    var a = j * 2 * Mathf.PI / around;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    // 底は平らで、横に張り出す
                    var p = s < 0 ? new Vector3(x + Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.35f) * w * 1.07f, Mathf.Max(0, 0.024f + s * 0.05f), z) : new Vector3(x + Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.8f) * w, 0.024f + s * (top - 0.024f), z);
                    // 上半分は本体色、底は白いゴム（テクスチャの下半分）
                    rows[i][j] = new Vtx { P = p, W = weight, Uv = new Vector2(i / (float)sections.Length, s < 0.12f ? 0.1f : 0.8f) };
                }
            }
            Sheet(rows, result, flip: false);
        }
        return Surface.SmoothNormals(result);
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
    float HairMask(Vector3 p)
    {
        float x = Mathf.Abs(p.x), y = p.y - eyeL.y, z = p.z - eyeL.z;
        var hairline = 0.060f + 0.012f * Mathf.SmoothStep(0, 1, x / 0.045f);
        var top = Mathf.Min(y - hairline, -0.004f - z + (y - hairline) * 1.2f);
        var sides = Mathf.Min(y - 0.012f, -0.062f - z);  // もみあげより後ろ
        var nape = Mathf.Min(y + 0.056f, -0.118f - z);   // 耳の後ろ〜うなじ
        return Mathf.Max(top, Mathf.Max(sides, nape));
    }

    static float Ellipse(Vector3 p, Vector2 c, float rx, float ry, float slope)
    {
        var x = Mathf.Abs(p.x) - c.x;
        var y = p.y - c.y - x * slope;
        return (1 - Mathf.Sqrt(x * x / (rx * rx) + y * y / (ry * ry))) * Mathf.Min(rx, ry);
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

    public List<Vtx[]> Brows() => Shell(p => Mathf.Min(Ellipse(p, new Vector2(Mathf.Abs(eyeL.x) + 0.002f, eyeL.y + 0.0225f), 0.025f, 0.0066f, 0.20f), p.z - eyeL.z + 0.02f), 0.004f, _ => 0.0040f);

    static float Tuft(Vector3 p, float sx, float sz) => Mathf.PerlinNoise(p.x * sx + 9, p.z * sz + p.y * 34 + 4) - 0.5f;

    public List<Vtx[]> Buzz() => Shell(HairMask, 0.010f, p => 0.0045f + Tuft(p, 300, 300) * 0.0016f);

    public List<Vtx[]> Short() => Shell(p => HairMask(p) + (p.z > eyeL.z - 0.05f ? 0.012f + Tuft(p, 90, 10) * 0.016f : 0), 0.013f, p =>
        0.019f + 0.012f * Mathf.InverseLerp(eyeL.y + 0.06f, headTop.y, p.y) + Tuft(p, 120, 42) * 0.022f);

    public List<Vtx[]> Pompadour()
    {
        var hair = Shell(HairMask, 0.012f, p => 0.014f + Tuft(p, 36, 160) * 0.006f + 0.008f * Mathf.InverseLerp(headTop.y - 0.06f, headTop.y, p.y));
        // ひさしのように前へ突き出す大きな塊。シルエットで誰か分かるようにする
        ReadOnlySpan<(float y, float z, float w, float r)> spine = [(0.085f, -0.135f, 0.045f, 0.006f), (0.094f, -0.100f, 0.066f, 0.028f), (0.098f, -0.055f, 0.076f, 0.044f), (0.100f, -0.010f, 0.080f, 0.050f),
            (0.101f, 0.035f, 0.078f, 0.050f), (0.100f, 0.078f, 0.070f, 0.046f), (0.098f, 0.106f, 0.054f, 0.036f), (0.0975f, 0.120f, 0.030f, 0.020f), (0.097f, 0.124f, 0.0003f, 0.0003f)];
        hair.AddRange(Loft(spine, 24));
        return hair;
    }

    /// <summary>前後に伸びる塊。(目からの高さ, 目からの前後, 半幅, 半分の厚み)</summary>
    List<Vtx[]> Loft(ReadOnlySpan<(float y, float z, float w, float r)> spine, int around)
    {
        List<Vtx[]> rows = [], result = [];
        var weight = new BoneWeight { boneIndex0 = h.BoneNames.IndexOf("head"), weight0 = 1 };
        const int fine = 4;
        for (var i = 0; i <= (spine.Length - 1) * fine; i++)
        {
            var k = Mathf.Min(i / fine, spine.Length - 2);
            var t = i / (float)fine - k;
            var (a, b) = (spine[k], spine[k + 1]);
            var row = new Vtx[around + 1];
            for (var j = 0; j <= around; j++)
            {
                var angle = j % around * 2 * Mathf.PI / around;
                var groove = 1 + 0.035f * Mathf.Sin(angle * 9); // くしの跡
                row[j] = new Vtx
                {
                    P = new Vector3(Mathf.Cos(angle) * Mathf.Lerp(a.w, b.w, t) * groove, eyeL.y + Mathf.Lerp(a.y, b.y, t) + Mathf.Sin(angle) * Mathf.Lerp(a.r, b.r, t) * groove, eyeL.z + Mathf.Lerp(a.z, b.z, t)),
                    W = weight, Uv = new Vector2(j / (float)around * 2, i * 0.03f),
                };
            }
            rows.Add(row);
        }
        Sheet(rows, result, flip: false);
        return Surface.SmoothNormals(result);
    }

    public List<Vtx[]> Mohawk()
    {
        var hair = Shell(p => Mathf.Min(HairMask(p), 0.026f - Mathf.Abs(p.x)), 0.008f, _ => 0.012f);
        // 額からうなじまでの弧に、とがった板を立てる
        var weight = new BoneWeight { boneIndex0 = h.BoneNames.IndexOf("head"), weight0 = 1 };
        var center = new Vector3(0, eyeL.y + 0.045f, eyeL.z - 0.095f);
        const int steps = 54;
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            List<Vtx[]> rows = [], sheet = [];
            for (var i = 0; i <= steps; i++)
            {
                var a = Mathf.Lerp(58, -128, i / (float)steps) * Mathf.Deg2Rad;
                var d = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
                var root = Surface.Raycast(body, center + d * 0.4f, -d, out var hit) ? (hit.P - center).magnitude : 0.1f;
                var saw = Mathf.Abs(i % 6 - 3) / 3f;
                var tall = (0.085f + 0.050f * saw) * Mathf.Sin(Mathf.Clamp01((i + 5) / (steps + 8f)) * Mathf.PI * 0.93f);
                var row = new Vtx[5];
                for (var j = 0; j < 5; j++)
                {
                    var t = j / 4f;
                    row[j] = new Vtx { P = center + d * (root - 0.004f + tall * t) + new Vector3(side * 0.022f * Mathf.Pow(1 - t, 0.7f), 0, -0.018f * t), W = weight, Uv = new Vector2(i * 0.11f, t * 0.4f) };
                }
                rows.Add(row);
            }
            Sheet(rows, sheet, flip: side > 0);
            hair.AddRange(Surface.SmoothNormals(sheet));
        }
        return hair;
    }

    public List<Vtx[]> Long()
    {
        var hair = Shell(p => HairMask(p) + (p.z > eyeL.z - 0.05f ? 0.012f + Tuft(p, 60, 10) * 0.014f : 0.004f), 0.013f, p => 0.020f + Tuft(p, 90, 30) * 0.010f);
        // 耳の後ろから肩まで垂れる
        int head = h.BoneNames.IndexOf("head"), neckBone = h.BoneNames.IndexOf("neck_01");
        var c = new Vector3(0, 0, eyeL.z - 0.085f);
        List<Vtx[]> rows = [], sheet = [];
        for (var i = 0; i <= 14; i++)
        {
            var t = i / 14f;
            var row = new Vtx[41];
            for (var j = 0; j <= 40; j++)
            {
                var deg = Mathf.Lerp(82, 278, j / 40f);
                var a = deg * Mathf.Deg2Rad;
                var strand = Mathf.Sin(j * 1.9f) * 0.5f + Mathf.Sin(j * 0.7f + 1) * 0.5f;
                float rx = Mathf.Lerp(0.088f, 0.112f, t) + strand * 0.005f * (0.4f + t), rz = Mathf.Lerp(0.104f, 0.128f, t) + strand * 0.005f;
                var y = eyeL.y + 0.055f - t * (0.205f + strand * 0.030f);
                var weight = new BoneWeight { boneIndex0 = head, boneIndex1 = neckBone, weight1 = Mathf.Clamp01((t - 0.45f) * 1.2f) };
                weight.weight0 = 1 - weight.weight1;
                row[j] = new Vtx { P = new Vector3(Mathf.Sin(a) * rx, y, c.z + Mathf.Cos(a) * rz), W = weight, Uv = new Vector2(j * 0.09f, t * 0.6f) };
            }
            rows.Add(row);
        }
        Sheet(rows, sheet, flip: true);
        hair.AddRange(Surface.SmoothNormals(sheet));
        return hair;
    }

    /// <summary>口を開けたときに見える前歯と舌。下の歯と舌は、顎と一緒に下がる。素体のままだと上の歯が唇に隠れるので、少し下げる。</summary>
    public List<Vtx[]> Teeth() => [.. OnHead("helper-upper-teeth", -0.0065f, 0.068f), .. OnHead("helper-lower-teeth", -0.005f, 0.068f)];
    public List<Vtx[]> Tongue() => OnHead("helper-tongue", 0, -1);

    static Vector3 Center(Vtx[] t) => (t[0].P + t[1].P + t[2].P) / 3;

    /// <param name="front">顎の付け根からこれより前だけを残す</param>
    List<Vtx[]> OnHead(string group, float lift, float front)
    {
        var weight = new BoneWeight { boneIndex0 = h.BoneNames.IndexOf("head"), weight0 = 1 };
        return h.Groups[group].FindAll(t => Center(t).z > h.JawHinge.z + front).ConvertAll(t => System.Array.ConvertAll(t, v => { (v.W, v.P.y) = (weight, v.P.y + lift); return v; }));
    }

    public List<Vtx[]> Eyes()
    {
        List<Vtx[]> result = [];
        foreach (var side in (ReadOnlySpan<string>)["l", "r"])
        {
            var tris = h.Groups[$"helper-{side}-eye"];
            var b = new Bounds(tris[0][0].P, Vector3.zero);
            foreach (var t in tris) foreach (var v in t) b.Encapsulate(v.P);
            var r = b.extents.y;
            foreach (var t in tris)
            {
                var n = new Vtx[3];
                for (var i = 0; i < 3; i++)
                {
                    n[i] = t[i];
                    var d = t[i].P - b.center;
                    n[i].Uv = d.z > 0 ? new Vector2(d.x / r * 0.5f + 0.5f, d.y / r * 0.5f + 0.5f) : new Vector2(0.02f, 0.5f);
                }
                result.Add(n);
            }
        }
        return result;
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

    // ---- 肌の色むら（白を基準にした倍率。肌の色は材質の色で決める） ----

    public Color SkinTone(Vector3 p)
    {
        var c = Color.white * (1 + (Mathf.PerlinNoise(p.x * 60 + 5, p.y * 60 + p.z * 40) - 0.5f) * 0.07f - 0.05f);
        float x = Mathf.Abs(p.x), y = p.y - eyeL.y, z = p.z - eyeL.z;
        void Tint(Color to, float k) => c = Color.Lerp(c, to, Mathf.Clamp01(k));
        static float Blob(float dx, float dy, float rx, float ry) => Mathf.Exp(-(dx * dx / (rx * rx) + dy * dy / (ry * ry)));
        if (y > -0.14f && z > -0.09f && x < 0.09f)
        {
            Tint(new Color(1, 0.74f, 0.70f), Blob(x - 0.043f, y + 0.040f, 0.022f, 0.016f) * 0.40f);
            Tint(new Color(1, 0.72f, 0.68f), Blob(x, y + 0.042f, 0.017f, 0.013f) * 0.35f * (z > 0 ? 1 : 0));
            Tint(new Color(0.76f, 0.50f, 0.50f), Blob(x, p.y - mouth.y, 0.022f, 0.0065f) * 0.85f * (z > -0.02f ? 1 : 0));
            Tint(new Color(0.62f, 0.52f, 0.50f), Blob(x - Mathf.Abs(eyeL.x), y - 0.004f, 0.019f, 0.010f) * 0.45f); // 目の周りの影
            Tint(new Color(0.80f, 0.74f, 0.74f), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.062f, -0.090f, y - x * 0.35f)) * 0.42f); // 剃り残しの青み
            Tint(new Color(0.80f, 0.62f, 0.58f), Blob(x - Mathf.Abs(eyeL.x), y + 0.017f, 0.017f, 0.006f) * 0.55f); // 目の下のたるみ
        }
        if (Arm(p) > 2) Tint(new Color(1, 0.80f, 0.76f), 0.22f);
        c.a = 1;
        return c;
    }
}
