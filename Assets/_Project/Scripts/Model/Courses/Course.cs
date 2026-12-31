using System;
using System.Collections.Generic;
using System.Numerics;

namespace SheepDerby.Model.Courses;

public enum CourseId : byte { SiloFarm, GrainRoad, BarnHill }

/// <summary>道の中心の通り道。Half は道幅の半分 (m)。</summary>
public readonly record struct ControlPoint(float X, float Z, float Y, float Half);

/// <summary>コース上の点。S はスタートからの道のり、Side は中心から右へのずれ (m)。</summary>
public readonly record struct Spot(float S, float Side);

/// <summary>ジャンプ台・クローバー・ぬかるみなど、踏むと効く区画。</summary>
public readonly record struct Patch(float S, float Side, float Length, float HalfWidth)
{
    public bool Contains(float s, float side, float length)
    {
        var d = Course.Wrap(s - S, length);
        return d >= 0 && d <= Length && MathF.Abs(side - Side) <= HalfWidth;
    }
}

public enum MoverKind : byte
{
    /// <summary>道を行ったり来たりする羊の群れ。</summary>
    Herd,
    /// <summary>道の端をのろのろ進むトラクター。</summary>
    Tractor,
    /// <summary>坂の上から転がってくる大きな干し草。</summary>
    BigRoll,
}

/// <summary>決まった動きを繰り返す障害物。位置は時刻だけで決まる。</summary>
/// <param name="S">始まりの道のり</param>
/// <param name="Travel">動く距離 (m)。Herd は横、ほかは道に沿って</param>
/// <param name="Period">1往復または1周の時間 (フレーム)</param>
/// <param name="Phase">時刻のずれ (フレーム)</param>
public readonly record struct Mover(MoverKind Kind, float S, float Side, float Travel, int Period, int Phase, float Radius)
{
    /// <summary>進み具合。0〜1。</summary>
    public float Turn(int tick) => (tick + Phase) % Period / (float)Period;

    public Spot At(int tick)
    {
        var t = Turn(tick);
        if (Kind is not MoverKind.Herd) return new(S + Travel * t, Side);
        // 渡る → 草を食べる → 戻る → 草を食べる
        var x = t switch { < 0.3f => t / 0.3f, < 0.5f => 1, < 0.8f => 1 - (t - 0.5f) / 0.3f, _ => 0 };
        x = x * x * (3 - 2 * x);
        return new(S, Side + Travel * (x - 0.5f));
    }
}

/// <summary>
/// 閉じた1周のコース。中心線を約1mおきの点に直して持つ。
/// 走る計算も、見た目の生成も、ここの同じ点を使う。
/// </summary>
public sealed class Course
{
    readonly Vector3[] points;
    readonly Vector3[] tangents;
    readonly float[] halves;
    readonly float step;

    public Course(CourseId id, string name, string caption, string photo, ControlPoint[] control)
    {
        (Id, Name, Caption, Photo) = (id, name, caption, photo);
        // 細かく刻んでから、道のりが等間隔になるように取り直す
        const int fine = 64;
        List<(Vector3 P, float Half)> raw = [];
        for (var i = 0; i < control.Length; i++)
            for (var k = 0; k < fine; k++) raw.Add(Spline(control, i, k / (float)fine));
        var length = new float[raw.Count + 1];
        for (var i = 0; i < raw.Count; i++) length[i + 1] = length[i] + Flat(raw[(i + 1) % raw.Count].P - raw[i].P).Length();
        Length = length[^1];
        var n = (int)MathF.Round(Length);
        step = Length / n;
        (points, halves, tangents) = (new Vector3[n], new float[n], new Vector3[n]);
        for (int i = 0, at = 0; i < n; i++)
        {
            var s = i * step;
            while (length[at + 1] <= s) at++;
            var t = (s - length[at]) / (length[at + 1] - length[at]);
            var (a, b) = (raw[at], raw[(at + 1) % raw.Count]);
            (points[i], halves[i]) = (Vector3.Lerp(a.P, b.P, t), a.Half + (b.Half - a.Half) * t);
        }
        for (var i = 0; i < n; i++) tangents[i] = Vector3.Normalize(Flat(points[(i + 1) % n] - points[(i + n - 1) % n]));
    }

    public CourseId Id { get; }
    public string Name { get; }
    public string Caption { get; }
    /// <summary>背景に使う写真のファイル名。</summary>
    public string Photo { get; }
    /// <summary>1周の長さ (m)。</summary>
    public float Length { get; }
    public int Count => points.Length;

    public Spot[] Boxes { get; init; } = [];
    /// <summary>道に積まれた干し草。ぶつかると崩れる。</summary>
    public Spot[] Bales { get; init; } = [];
    public (Patch Area, float Height)[] Ramps { get; init; } = [];
    public Patch[] Clovers { get; init; } = [];
    public Patch[] Muds { get; init; } = [];
    public Mover[] Movers { get; init; } = [];

    static Vector3 Flat(Vector3 v) => new(v.X, 0, v.Z);

    static (Vector3, float) Spline(ControlPoint[] c, int i, float t)
    {
        ControlPoint a = c[(i + c.Length - 1) % c.Length], b = c[i], d = c[(i + 1) % c.Length], e = c[(i + 2) % c.Length];
        float t2 = t * t, t3 = t2 * t;
        float F(float p0, float p1, float p2, float p3) => 0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3);
        return (new(F(a.X, b.X, d.X, e.X), F(a.Y, b.Y, d.Y, e.Y), F(a.Z, b.Z, d.Z, e.Z)), F(a.Half, b.Half, d.Half, e.Half));
    }

    /// <summary>差を -半周〜+半周 に直す。</summary>
    public static float Wrap(float d, float length)
    {
        d %= length;
        return d > length * 0.5f ? d - length : d < -length * 0.5f ? d + length : d;
    }

    public float Repeat(float s) { s %= Length; return s < 0 ? s + Length : s; }

    (int I, int J, float T) Find(float s)
    {
        var x = Repeat(s) / step;
        var i = (int)x;
        return (i % points.Length, (i + 1) % points.Length, x - i);
    }

    public Vector3 Center(float s) { var (i, j, t) = Find(s); return Vector3.Lerp(points[i], points[j], t); }
    /// <summary>進む向き（水平）。</summary>
    public Vector3 Forward(float s) { var (i, j, t) = Find(s); return Vector3.Normalize(Vector3.Lerp(tangents[i], tangents[j], t)); }
    /// <summary>進む向きから見て右。</summary>
    public Vector3 Right(float s) { var f = Forward(s); return new(f.Z, 0, -f.X); }
    public float Half(float s) { var (i, j, t) = Find(s); return halves[i] + (halves[j] - halves[i]) * t; }
    /// <summary>1m あたり何ラジアン曲がるか。右が正。</summary>
    public float Bend(float s)
    {
        Vector3 a = Forward(s - 3), b = Forward(s + 3);
        return MathF.Asin(Math.Clamp(a.Z * b.X - a.X * b.Z, -1, 1)) / 6;
    }

    public Vector3 At(float s, float side) => Center(s) + Right(s) * side + new Vector3(0, RampHeight(s, side), 0);
    public Vector3 At(Spot x) => At(x.S, x.Side);
    /// <summary>+Z を 0 とした向き (rad)。右回りが正。</summary>
    public float Yaw(float s) { var f = Forward(s); return MathF.Atan2(f.X, f.Z); }

    public float Ground(float s, float side) => Center(s).Y + RampHeight(s, side);

    float RampHeight(float s, float side)
    {
        foreach (var (area, height) in Ramps)
            if (area.Contains(s, side, Length)) return Wrap(s - area.S, Length) / area.Length * height;
        return 0;
    }

    /// <summary>位置を道のりと横ずれに直す。hint の近くだけを探すので、隣り合う別の道には飛ばない。</summary>
    public Spot Project(Vector3 p, float hint, int range = 14)
    {
        var start = (int)(Repeat(hint) / step);
        var (best, distance) = (start, float.MaxValue);
        for (var k = -range; k <= range; k++)
        {
            var i = (start + k + points.Length) % points.Length;
            var d = Flat(p - points[i]).LengthSquared();
            if (d < distance) (best, distance) = (i, d);
        }
        var f = tangents[best];
        var to = Flat(p - points[best]);
        return new(Repeat(best * step + Vector3.Dot(to, f)), to.X * f.Z - to.Z * f.X);
    }

    /// <summary>どこからでも一番近い道のり。見た目の地面を作るときに使う。</summary>
    public Spot Nearest(Vector3 p) => Project(p, 0, points.Length / 2);
}
