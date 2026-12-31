using System;
using System.Collections.Generic;
using UnityEngine;

namespace SheepDerby.Editor.Characters;

/// <summary>中年らしさを出す頭の部品。薄い髪・眼鏡・口ひげ・ねじり鉢巻き。</summary>
public sealed partial class Tailor
{
    BoneWeight OnlyHead => new() { boneIndex0 = h.BoneNames.IndexOf("head"), weight0 = 1 };

    /// <summary>頭のてっぺんが禿げ、横と後ろだけに残った髪。</summary>
    public List<Vtx[]> Horseshoe() => Shell(p => Mathf.Min(HairMask(p), 0.052f + (eyeL.z - 0.05f - p.z) * 0.06f - (p.y - eyeL.y) + Tuft(p, 80, 40) * 0.012f), 0.012f, p => 0.0095f + Tuft(p, 160, 90) * 0.006f);

    /// <summary>横に残った髪を伸ばし、頭のてっぺんへ1本ずつ渡した髪。</summary>
    public List<Vtx[]> Barcode()
    {
        var hair = Horseshoe();
        const int strands = 11, steps = 30;
        for (var k = 0; k < strands; k++)
        {
            var z = eyeL.z + Mathf.Lerp(-0.020f, -0.150f, k / (strands - 1f));
            var center = new Vector3(0, eyeL.y + 0.030f, z);
            List<Vtx[]> rows = [], sheet = [];
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                var a = Mathf.Lerp(80, -66 + k % 3 * 7, t) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                var sway = new Vector3(0, 0, Mathf.Sin(t * 5 + k * 1.7f) * 0.0022f);
                if (!Surface.Raycast(body, center + sway + d * 0.3f, -d, out var hit)) continue;
                var width = 0.0026f * Mathf.Min(1, (1 - t) * 6);
                var row = new Vtx[3];
                for (var j = 0; j < 3; j++) row[j] = new() { P = hit.P + d * (j == 1 ? 0.0034f : 0.0012f) + Vector3.forward * (width * (j - 1)), W = OnlyHead, Uv = new(k * 0.3f + j * 0.02f, t) };
                rows.Add(row);
            }
            Sheet(rows, sheet, flip: false);
            hair.AddRange(Surface.SmoothNormals(sheet));
        }
        return hair;
    }

    /// <summary>胸に垂れるネクタイ。下着の上に締める。</summary>
    public List<Vtx[]> Necktie()
    {
        var under = Inner();
        List<Vtx[]> all = [.. body, .. under], rows = [], sheet = [];
        ReadOnlySpan<(float y, float w)> shape = [(0.545f, 0.020f), (0.525f, 0.024f), (0.505f, 0.013f), (0.44f, 0.019f), (0.36f, 0.025f), (0.28f, 0.031f), (0.21f, 0.036f), (0.165f, 0.004f)];
        const int fine = 4;
        for (var i = 0; i <= (shape.Length - 1) * fine; i++)
        {
            var k = Mathf.Min(i / fine, shape.Length - 2);
            var t = i / (float)fine - k;
            float y = Y(Mathf.Lerp(shape[k].y, shape[k + 1].y, t)), w = Mathf.Lerp(shape[k].w, shape[k + 1].w, t);
            if (!Surface.Raycast(all, new(0, y, 0.6f), Vector3.back, out var hit)) continue;
            var row = new Vtx[5];
            for (var j = 0; j < 5; j++)
            {
                var side = (j - 2) / 2f;
                var knot = k < 2 ? 0.010f : 0.004f;
                row[j] = new() { P = hit.P + new Vector3(side * w, 0, 0.010f + knot * (1 - side * side)), W = hit.W };
            }
            rows.Add(row);
        }
        Sheet(rows, sheet, flip: false);
        ClothUv(sheet);
        return Surface.SmoothNormals(sheet);
    }

    /// <summary>口の上に生やしたひげ。端が少し垂れる。</summary>
    public List<Vtx[]> Mustache() => Shell(p => Mathf.Min(Ellipse(p, new(0.0135f, mouth.y + 0.0125f), 0.0215f, 0.0075f, -0.34f), p.z - eyeL.z + 0.004f), 0.004f, p => 0.0065f + Tuft(p, 420, 60) * 0.004f);

    /// <summary>額に巻いた、ねじった手ぬぐい。</summary>
    public List<Vtx[]> Headband()
    {
        // 後ろへ向かって少し下がる輪
        float Height(Vector3 p) => p.y - eyeL.y - 0.066f - (p.z - eyeL.z) * 0.10f;
        var band = Shell(p => 0.0125f - Mathf.Abs(Height(p)), 0.006f, p => 0.0155f + 0.0045f * Mathf.Sin(Mathf.Atan2(p.x, p.z - eyeL.z + 0.09f) * 26 + Height(p) * 210));
        // 額の右寄りの結び目
        var at = new Vector3(0.034f, eyeL.y + 0.068f, eyeL.z + 0.040f);
        foreach (var (angle, length) in (ReadOnlySpan<(float, float)>)[(35, 0.052f), (-20, 0.046f)])
        {
            var dir = Quaternion.Euler(0, 0, -angle) * Vector3.up;
            band.AddRange(Tube([at - dir * 0.012f, at + Vector3.forward * 0.010f, at + dir * (length * 0.5f) + Vector3.forward * 0.013f, at + dir * length + Vector3.forward * 0.004f], [0.008f, 0.011f, 0.009f, 0.005f], 8, false));
        }
        return band;
    }

    /// <summary>四角い太めの眼鏡。レンズは無く、縁だけ。</summary>
    public List<Vtx[]> Glasses()
    {
        List<Vtx[]> result = [];
        var x0 = Mathf.Abs(eyeL.x);
        var front = eyeL.z + 0.026f;
        float Depth(float x) => front - 0.9f * x * x / 0.07f * 0.35f;
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            List<Vector3> rim = [];
            for (var i = 0; i < 28; i++)
            {
                var a = i * Mathf.PI * 2 / 28;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                var x = x0 + 0.001f + Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.55f) * 0.0245f;
                rim.Add(new(side * x, eyeL.y - 0.002f + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.55f) * 0.0165f, Depth(x)));
            }
            result.AddRange(Tube(rim, [0.0019f], 6, true));
            float hinge = x0 + 0.0255f, ear = 0.076f;
            result.AddRange(Tube([new(side * hinge, eyeL.y + 0.006f, Depth(hinge)), new(side * (ear - 0.002f), eyeL.y + 0.007f, front - 0.030f), new(side * ear, eyeL.y + 0.006f, front - 0.085f), new(side * ear, eyeL.y - 0.010f, front - 0.118f)], [0.0018f], 6, false));
        }
        result.AddRange(Tube([new(-0.0085f, eyeL.y + 0.002f, front), new(0, eyeL.y + 0.005f, front + 0.002f), new(0.0085f, eyeL.y + 0.002f, front)], [0.0018f], 6, false));
        return result;
    }

    /// <summary>頭に付いた、折れ線に沿う丸い管。radius は1つなら全体で同じ太さ。</summary>
    List<Vtx[]> Tube(IReadOnlyList<Vector3> path, ReadOnlySpan<float> radius, int sides, bool closed)
    {
        List<Vtx[]> rows = [], result = [];
        var count = closed ? path.Count + 1 : path.Count;
        for (var i = 0; i < count; i++)
        {
            Vector3 p = path[i % path.Count], next = path[closed ? (i + 1) % path.Count : Mathf.Min(i + 1, path.Count - 1)], last = path[closed ? (i + path.Count - 1) % path.Count : Mathf.Max(i - 1, 0)];
            var turn = Quaternion.LookRotation(next - last, Mathf.Abs((next - last).normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
            var row = new Vtx[sides + 1];
            for (var j = 0; j <= sides; j++)
            {
                var a = j % sides * Mathf.PI * 2 / sides;
                row[j] = new() { P = p + turn * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius[radius.Length == 1 ? 0 : i], W = OnlyHead, Uv = new(j * 0.1f, i * 0.1f) };
            }
            rows.Add(row);
        }
        Sheet(rows, result, flip: false);
        return Surface.SmoothNormals(result);
    }
}
