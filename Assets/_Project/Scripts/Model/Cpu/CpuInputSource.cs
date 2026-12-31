using System;
using System.Numerics;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;

namespace SheepDerby.Model.Cpu;

/// <summary>
/// CPU の操作。人と同じ操作だけでレースをし、速さそのものに手は加えない。
/// 弱い CPU は、踏み込みが甘く、ふらつき、よけ損ない、アイテムを出し惜しむ。
/// </summary>
/// <param name="rival">追い上げの基準にする走者（手元の人）</param>
public sealed class CpuInputSource(int me, int rival, CpuRow level, uint seed) : IInputSource
{
    uint random = seed * 2654435761u + (uint)me * 97 + 1;
    float lane, wanted, ease = 1;
    int holding, revAt = -1, wait;
    bool drifting;

    float Random() { random ^= random << 13; random ^= random >> 17; random ^= random << 5; return (random >> 8) / 16777216f; }

    public bool TryGet(int tick, Simulation sim, out PlayerInput input)
    {
        var state = sim.State;
        ref readonly var r = ref state.Racers[me];
        if (state.Phase is RacePhase.Countdown) { input = Rev(sim); return true; }
        var (course, rules) = (sim.Course, sim.Balance.Rules);
        if (tick % 6 == me % 6) Choose(sim, r);
        lane += Math.Clamp(wanted - lane, -7 * Simulation.Dt, 7 * Simulation.Dt);

        var wobble = MathF.Sin(tick * 0.021f + me * 2.1f) * level.Wander;
        var ahead = 7 + MathF.Max(0, r.Speed) * 0.42f;
        var limit = course.Half(r.S + ahead) - 1;
        // 曲がり角では内側を通る
        var inside = Math.Clamp(course.Bend(r.S + ahead + 6) * 60, -1.8f, 1.8f);
        var (steer, error) = Steering.Toward(course, r, ahead, Math.Clamp(lane + wobble + inside, -limit, limit), rules);

        var buttons = Buttons.None;
        var bend = MathF.Abs(course.Bend(r.S + 6 + r.Speed * 0.35f));
        if (r.Speed < rules.TopSpeed * ease * 1.02f || r.Boost > 0) buttons |= Buttons.Accel;
        if (MathF.Abs(error) > 1.0f && r.Speed > rules.TopSpeed * 0.6f) buttons = Buttons.Brake;
        if (Drift(r, bend, error, rules)) buttons |= Buttons.Drift;
        if (Ram(sim, r)) buttons |= Buttons.Ram;
        buttons |= Item(sim, r, bend);
        if (r.Speed < 2 && MathF.Abs(error) > 1.8f) (steer, buttons) = (MathF.Sign(error), Buttons.Accel); // 逆を向いたら回って戻る
        input = PlayerInput.From(steer, buttons);
        return true;
    }

    PlayerInput Rev(Simulation sim)
    {
        var rules = sim.Balance.Rules;
        if (revAt < 0) revAt = Random() < level.StartDash ? (rules.StartDashEarly + rules.StartDashLate) / 2 : rules.StartDashLate / 2;
        return new(0, rules.CountdownFrames - sim.State.PhaseTick <= revAt ? Buttons.Accel : Buttons.None);
    }

    /// <summary>この先の道で、いちばん得な横位置を選ぶ。</summary>
    void Choose(Simulation sim, in Racer r)
    {
        var (course, state) = (sim.Course, sim.State);
        // 速さは腕の差と、手元の人との差で決まる。離れすぎると緩め、置いていかれると踏み込む
        ease = level.Speed;
        if (rival >= 0 && rival != me)
            ease += Math.Clamp((sim.Progress(state.Racers[rival]) - sim.Progress(r)) / 120, -1, 1) * level.Rubber;

        var here = r.S;
        float best = float.MinValue, half = course.Half(r.S + 20) - 1.2f;
        for (var k = -4; k <= 4; k++)
        {
            var side = k / 4f * half;
            var score = -MathF.Abs(side - r.Side) * 0.25f - MathF.Abs(side) * 0.12f;
            for (var b = 0; b < state.Boxes.Length; b++)
                if (state.Boxes[b] == 0 && r is { Item: ItemId.None, Roulette: 0 }) score += Pull(course.Boxes[b], side, 45, 1.4f) * 3;
            foreach (var x in course.Clovers) score += Pull(new(x.S, x.Side), side, 45, 1.5f) * 2.5f;
            for (var b = 0; b < state.Bales.Length; b++) if (state.Bales[b] == 0) score -= Pull(course.Bales[b], side, 40, 2.4f) * 6 * level.Dodge;
            foreach (var x in course.Muds) if (x.Contains(r.S + 14, side, course.Length) || x.Contains(r.S + 24, side, course.Length)) score -= 4 * level.Dodge;
            foreach (var x in course.Movers) score -= Pull(x.At(state.Tick + 40), side, 45, x.Radius + 1.8f) * 7 * level.Dodge;
            foreach (ref readonly var x in state.Shots.AsSpan()) if (x.Kind is ShotKind.HayRoll) score -= Pull(new(x.S, x.Side), side, 40, 2.6f) * 6 * level.Dodge;
            // 遅い羊の真後ろに詰まらない
            for (var i = 0; i < state.Racers.Length; i++)
                if (i != me && state.Racers[i].Speed < r.Speed - 1.5f) score -= Pull(new(state.Racers[i].S, state.Racers[i].Side), side, 14, 1.9f) * 2;
            if (score > best) (best, wanted) = (score, side);
        }

        float Pull(Spot at, float side, float range, float width)
        {
            var d = Course.Wrap(at.S - here, course.Length);
            return d < 1 || d > range ? 0 : MathF.Max(0, 1 - MathF.Abs(at.Side - side) / width);
        }
    }

    bool Drift(in Racer r, float bend, float error, Rules rules)
    {
        if (drifting)
        {
            holding++;
            // 溜めた段を捨てないよう、曲がり終わったら放す
            if (r.Helpless || holding > 16 && !r.Drifting && !r.Air || r.Drifting && (bend < 0.012f || error * r.DriftDir < -0.32f)) drifting = false;
            if (!drifting) wait = 20;
            return drifting;
        }
        if (--wait > 0 || r.Air || r.Helpless || bend < 0.027f || MathF.Abs(error) < 0.12f || r.Speed < rules.DriftMinSpeed + 3) return false;
        wait = 90;
        if (Random() > level.Drift) return false;
        (drifting, holding) = (true, 0);
        return true;
    }

    bool Ram(Simulation sim, in Racer r)
    {
        if (r.RamWait > 0 || r.Helpless || r.Stamina < sim.Balance.Rules.RamCost) return false;
        for (var i = 0; i < sim.State.Racers.Length; i++)
        {
            if (i == me) continue;
            ref readonly var x = ref sim.State.Racers[i];
            var d = Course.Wrap(x.S - r.S, sim.Course.Length);
            if (d is > 0.6f and < 4 && MathF.Abs(x.Side - r.Side) < 1.6f && x is { Invuln: 0, Golden: 0 } && Random() < level.Ram * 0.09f) return true;
        }
        // 干し草にぶつかりそうなら突き破る
        for (var b = 0; b < sim.State.Bales.Length; b++)
            if (sim.State.Bales[b] == 0 && Course.Wrap(sim.Course.Bales[b].S - r.S, sim.Course.Length) is > 1 and < 7 && MathF.Abs(sim.Course.Bales[b].Side - r.Side) < 1.5f && level.Ram > 0.25f) return true;
        return false;
    }

    Buttons Item(Simulation sim, in Racer r, float bend)
    {
        if (r.Item is ItemId.None || r.Helpless) { itemAge = 0; return 0; }
        if (++itemAge < level.ItemDelay) return 0;
        float ahead = float.MaxValue, behind = float.MaxValue;
        for (var i = 0; i < sim.State.Racers.Length; i++)
        {
            if (i == me) continue;
            var d = sim.Progress(sim.State.Racers[i]) - sim.Progress(r);
            if (d > 0) ahead = MathF.Min(ahead, d); else behind = MathF.Min(behind, -d);
        }
        var good = r.Item switch
        {
            ItemId.Hay => bend < 0.012f && r.Boost == 0,
            ItemId.Clippers => ahead < 45,
            ItemId.HayRoll => behind < 25,
            ItemId.Bell => ahead < sim.Balance.Rules.BellRange * 0.7f,
            _ => true,
        };
        if (!good && itemAge < level.ItemDelay + 600) return 0;
        // 押しっぱなしでは出ないので、1フレームおきに押す
        return itemAge % 2 == 0 ? Buttons.Item : 0;
    }
    int itemAge;
}
