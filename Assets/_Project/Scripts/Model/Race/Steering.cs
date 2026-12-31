using System;
using System.Numerics;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;

namespace SheepDerby.Model.Race;

/// <summary>道に沿って走るためのハンドルの計算。CPU と、ゴール後の流しが使う。</summary>
public static class Steering
{
    public static float WrapAngle(float a)
    {
        a %= MathF.PI * 2;
        return a > MathF.PI ? a - MathF.PI * 2 : a < -MathF.PI ? a + MathF.PI * 2 : a;
    }

    /// <summary>ahead 先の、中心から side ずれた所へ向かうハンドルと、向きの差 (rad)。</summary>
    public static (float Steer, float Error) Toward(Course course, in Racer r, float ahead, float side, Rules rules)
    {
        var to = course.At(r.S + ahead, side) - r.Position;
        var error = WrapAngle(MathF.Atan2(to.X, to.Z) - r.Yaw);
        if (!r.Drifting) return (Math.Clamp(error * 3.2f, -1, 1), error);
        // ドリフト中は曲がる速さの基準がずれているので、欲しい速さから逆算する
        var want = Math.Clamp(error * 3.2f, -1.6f, 1.6f) * r.DriftDir;
        return (Math.Clamp((want - rules.DriftBase) / rules.DriftRange, -1, 1) * r.DriftDir, error);
    }
}
