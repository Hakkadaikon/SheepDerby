using System;
using System.Numerics;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;

namespace SheepDerby.Model.Race;

/// <summary>1頭の走り。加速、ハンドル、ドリフト、ジャンプ、柵。</summary>
public sealed partial class Simulation
{
    static void Count(ref int ticks) { if (ticks > 0) ticks--; }

    void Drive(int i, ref Racer r, PlayerInput input)
    {
        var (rules, stats) = (Rules, Balance.Rider(r.Rider));
        var pressed = input.Buttons & ~r.Before;
        r.Before = input.Buttons;
        Timers(i, ref r);
        if (r.Helpless) (input, pressed) = (default, 0);

        // ---- 操作 ----
        r.Steer += Math.Clamp(input.Turn - r.Steer, -rules.SteerSpeed * Dt, rules.SteerSpeed * Dt);
        if ((pressed & Buttons.Ram) != 0) TryRam(i, ref r);
        if ((pressed & Buttons.Item) != 0) UseItem(i, ref r, input.Has(Buttons.Back));
        Drift(i, ref r, input, (pressed & Buttons.Drift) != 0);

        // ---- 速さ ----
        var top = rules.TopSpeed * stats.Speed * TopRate(r) * (i == Config.Player ? rules.PlayerRate : 1);
        if (r.Boost > 0 || r.Ramming)
        {
            if (r.Speed < top) r.Speed = MathF.Min(top, r.Speed + rules.BoostPush * Dt);
            else r.Speed += (top - r.Speed) * 3 * Dt;
        }
        else if (r.Helpless) r.Speed -= r.Speed * 1.6f * Dt;
        else if (input.Has(Buttons.Brake)) r.Speed = r.Speed > 0 ? MathF.Max(0, r.Speed - rules.Brake * Dt) : MathF.Max(-rules.ReverseSpeed, r.Speed - 8 * Dt);
        else if (input.Has(Buttons.Accel))
        {
            if (r.Speed < 0) r.Speed = MathF.Min(0, r.Speed + rules.Brake * Dt);
            // 最高速に近づくほど伸びが鈍る。遅い間は一定に押す
            var push = r.Speed > top ? (top - r.Speed) * 2.2f : MathF.Max(2.2f, (top - r.Speed) * rules.Acceleration * stats.Accel);
            r.Speed += push * Dt;
            if (push > 0) r.Speed = MathF.Min(r.Speed, MathF.Max(top, 0));
        }
        else r.Speed -= r.Speed * rules.Coast * Dt;

        // ---- 向き ----
        var grip = Math.Clamp(MathF.Abs(r.Speed) / 7, 0, 1) * (r.Speed < 0 ? -1 : 1) * (r.Air ? 0.7f : 1);
        var turn = r.Drifting
            ? r.DriftDir * (rules.DriftBase + rules.DriftRange * r.Steer * r.DriftDir)
            : r.Steer * rules.TurnRate * Math.Clamp(1.25f - r.Speed / 110, 0.85f, 1.25f);
        r.Yaw = Steering.WrapAngle(r.Yaw + turn * stats.Turn * grip * Dt);

        var forward = new Vector3(MathF.Sin(r.Yaw), 0, MathF.Cos(r.Yaw));
        r.Position += (forward * r.Speed + r.Push) * Dt;
        r.Push -= r.Push * rules.PushDrag * Dt;
    }

    void Timers(int i, ref Racer r)
    {
        Count(ref r.Boost); Count(ref r.RamTicks); Count(ref r.RamWait);
        Count(ref r.Spin); Count(ref r.Stumble); Count(ref r.Startle); Count(ref r.Golden); Count(ref r.Invuln);
        if (r.Shorn > 0 && --r.Shorn == 0) Emit(RaceEventKind.Regrow, i);
        r.Stamina = MathF.Min(Rules.StaminaMax, r.Stamina + Rules.StaminaRegen * Dt);
        if (r.Roulette > 0 && --r.Roulette == 0) DrawItem(i, ref r);
    }

    float TopRate(in Racer r)
    {
        var rate = 1f;
        if (r.Golden > 0) rate *= Rules.GoldenRate;
        if (r.Boost > 0) rate *= Rules.BoostRate;
        else if (r.Ramming) rate *= Rules.RamRate;
        else
        {
            if (r.Drifting) rate *= Rules.DriftSpeedRate;
            if (r.Golden <= 0 && !r.Air)
            {
                if (r.InMud) rate *= Rules.MudRate;
                else if (MathF.Abs(r.Side) > Course.Half(r.S)) rate *= Rules.GrassRate;
            }
        }
        if (r.Shorn > 0) rate *= Rules.ShornRate;
        if (r.Startle > 0) rate *= Rules.StartleRate;
        return rate;
    }

    void GiveBoost(int i, ref Racer r, BoostKind kind, int frames)
    {
        r.Boost = Math.Max(r.Boost, frames);
        Emit(RaceEventKind.Boost, i, (int)kind);
    }

    // ---- ドリフト ----

    void Drift(int i, ref Racer r, PlayerInput input, bool pressed)
    {
        var rules = Rules;
        if (r.Helpless) { StopDrift(ref r); return; }
        if (pressed && !r.Air)
        {
            (r.VerticalSpeed, r.Air) = (rules.HopSpeed, true);
            Emit(RaceEventKind.Hop, i);
        }
        if (!r.Drifting)
        {
            // 跳ねて着地したときにハンドルを切っていれば滑り出す
            if (input.Has(Buttons.Drift) && !r.Air && MathF.Abs(input.Turn) > 0.2f && r.Speed > rules.DriftMinSpeed)
            {
                (r.DriftDir, r.DriftCharge, r.DriftLevel) = ((sbyte)MathF.Sign(input.Turn), 0, 0);
                Emit(RaceEventKind.DriftStart, i, r.DriftDir);
            }
            return;
        }
        if (r.Speed < rules.DriftMinSpeed * 0.8f) { StopDrift(ref r); return; }
        if (!input.Has(Buttons.Drift))
        {
            var level = r.DriftLevel;
            StopDrift(ref r);
            if (level > 0) GiveBoost(i, ref r, (BoostKind)(level - 1), level switch { 1 => rules.DriftBoost1, 2 => rules.DriftBoost2, _ => rules.DriftBoost3 });
            return;
        }
        if (r.Air) return;
        r.DriftCharge += input.Turn * r.DriftDir > 0.3f ? 3 : 2; // 内側へ切り込むほど早く溜まる
        var now = r.DriftCharge >= rules.DriftLevel3 * 2 ? 3 : r.DriftCharge >= rules.DriftLevel2 * 2 ? 2 : r.DriftCharge >= rules.DriftLevel1 * 2 ? 1 : 0;
        if (now <= r.DriftLevel) return;
        r.DriftLevel = now;
        Emit(RaceEventKind.DriftLevel, i, now);
    }

    static void StopDrift(ref Racer r) => (r.DriftDir, r.DriftCharge, r.DriftLevel) = (0, 0, 0);

    // ---- 地面と柵 ----

    /// <summary>動いた後の位置を、道のり・地面・柵に合わせる。</summary>
    void Settle(int i, ref Racer r)
    {
        var (course, rules) = (Course, Rules);
        var before = r.S;
        var spot = course.Project(r.Position, r.S);
        var limit = course.Half(spot.S) + rules.Shoulder - rules.Radius;
        if (MathF.Abs(spot.Side) > limit)
        {
            var side = MathF.Sign(spot.Side) * limit;
            var fixedAt = course.At(spot.S, side);
            (r.Position.X, r.Position.Z) = (fixedAt.X, fixedAt.Z);
            HitWall(i, ref r, course.Right(spot.S) * -MathF.Sign(side));
            spot = spot with { Side = side };
        }
        (r.S, r.Side) = (spot.S, spot.Side);
        Ground(i, ref r, before);
        CountLap(i, ref r, before);
    }

    void HitWall(int i, ref Racer r, Vector3 inward)
    {
        var forward = new Vector3(MathF.Sin(r.Yaw), 0, MathF.Cos(r.Yaw));
        var into = -Vector3.Dot(forward * r.Speed + r.Push, inward);
        var outward = Vector3.Dot(r.Push, inward);
        if (outward < 0) r.Push -= inward * outward;
        if (into <= 0) return;
        // 柵に沿う向きへ少しずつ直す。止まって抜け出せなくなるのを防ぐ
        var along = course(r.S);
        var align = Steering.WrapAngle((Vector3.Dot(forward, along) >= 0 ? MathF.Atan2(along.X, along.Z) : MathF.Atan2(-along.X, -along.Z)) - r.Yaw);
        r.Yaw = Steering.WrapAngle(r.Yaw + Math.Clamp(align, -2.4f * Dt, 2.4f * Dt));
        if (into > 5.5f)
        {
            Emit(RaceEventKind.Wall, i, (int)into);
            r.Speed *= Rules.WallKeep + (1 - Rules.WallKeep) * Math.Clamp(1 - into / 22, 0, 1);
            r.Push += inward * MathF.Min(6, into * 0.5f);
            r.Yaw = Steering.WrapAngle(r.Yaw + align * 0.6f);
            StopDrift(ref r);
        }
        else r.Speed -= r.Speed * 0.9f * Dt;

        Vector3 course(float s) => Course.Forward(s);
    }

    void Ground(int i, ref Racer r, float before)
    {
        var (course, rules) = (Course, Rules);
        var ground = course.Ground(r.S, r.Side);
        if (!r.Air)
        {
            var climb = (ground - r.Position.Y) / Dt;
            // 登っていた勢いより地面が急に下がったら、そのまま飛び出す
            if (r.VerticalSpeed - climb > rules.JumpGap && r.VerticalSpeed > 1)
            {
                r.Air = true;
                Emit(RaceEventKind.Jump, i, (int)(r.VerticalSpeed * 10));
            }
            else
            {
                r.Position.Y = ground;
                r.VerticalSpeed = Math.Clamp(climb, -12, 12);
                return;
            }
        }
        r.VerticalSpeed -= rules.Gravity * Dt;
        r.Position.Y += r.VerticalSpeed * Dt;
        if (r.Position.Y > ground) return;
        var fall = (int)(-r.VerticalSpeed * 10);
        (r.Position.Y, r.VerticalSpeed, r.Air) = (ground, 0, false);
        Emit(RaceEventKind.Land, i, fall);
    }

    void CountLap(int i, ref Racer r, float before)
    {
        var length = Course.Length;
        if (before > length * 0.75f && r.S < length * 0.25f)
        {
            r.Lap++;
            if (r.Finished || r.Lap == 1) { if (r.Lap == 1) r.LapTick = 0; return; }
            var now = State.RaceTick;
            var lap = now - r.LapTick;
            r.LapTick = now;
            if (r.BestLap == 0 || lap < r.BestLap) r.BestLap = lap;
            if (r.Lap <= Config.Laps) { Emit(RaceEventKind.Lap, i, r.Lap); return; }
            // 同じフレームに入った羊は、同着として扱う
            r.FinishTick = now;
            State.Finishers++;
            var place = 1;
            foreach (ref readonly var x in State.Racers.AsSpan()) if (x.Finished && x.FinishTick < now) place++;
            Emit(RaceEventKind.Finish, i, place);
        }
        else if (before < length * 0.25f && r.S > length * 0.75f) r.Lap--; // 逆走で戻った分は数えない
    }
}
