using System;
using System.Numerics;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;

namespace SheepDerby.Model.Race;

/// <summary>牧場アイテム。</summary>
public sealed partial class Simulation
{
    /// <summary>後ろの順位ほど強い物が出る。人数が違っても、先頭・中ほど・最後尾の扱いは同じ。</summary>
    void DrawItem(int i, ref Racer r)
    {
        var last = State.Racers.Length - 1;
        var place = last == 0 ? 0 : (r.Rank - 1) / (float)last;
        var total = 0;
        foreach (var x in Balance.Items) total += Weight(x);
        var pick = Random() * total;
        r.Item = ItemId.Hay;
        foreach (var x in Balance.Items)
        {
            if ((pick -= Weight(x)) >= 0) continue;
            r.Item = x.Id;
            break;
        }
        r.Uses = Balance[r.Item].Uses;
        Emit(RaceEventKind.ItemGet, i, (int)r.Item);

        int Weight(ItemRow x)
        {
            if (x.Id is ItemId.Dog) foreach (ref readonly var shot in State.Shots.AsSpan()) if (shot.Kind is ShotKind.Dog) return 0; // 犬は一度に1匹
            return place switch { <= 0 => x.Lead, < 0.35f => x.Front, < 0.65f => x.Middle, < 1 => x.Back, _ => x.Last };
        }
    }

    void UseItem(int i, ref Racer r, bool back)
    {
        if (r.Item is ItemId.None || r.Finished) return;
        var item = r.Item;
        if (--r.Uses <= 0) (r.Item, r.Uses) = (ItemId.None, 0);
        Emit(RaceEventKind.ItemUse, i, (int)item);
        switch (item)
        {
            case ItemId.Hay: GiveBoost(i, ref r, BoostKind.Hay, Rules.HayFrames); break;
            case ItemId.Golden: (r.Golden, r.Shorn, r.Startle) = (Rules.GoldenFrames, 0, 0); break;
            case ItemId.Bell: Ring(i, r); break;
            case ItemId.Clippers: Launch(new() { Kind = ShotKind.Clippers, Owner = i, Target = back ? Behind(r) : AheadOf(r), Life = Rules.ClipperLife, S = r.S + (back ? -2.4f : 2.4f), Side = r.Side, Yaw = back ? r.Yaw + MathF.PI : r.Yaw }); break;
            case ItemId.HayRoll: Launch(new() { Kind = ShotKind.HayRoll, Owner = i, Target = -1, Life = Rules.RollLife, S = r.S - 2.8f, Side = r.Side, Yaw = r.Yaw }); break;
            case ItemId.Dog: Launch(new() { Kind = ShotKind.Dog, Owner = i, Target = AtRank(1), Life = Rules.DogLife, S = r.S + 2, Side = r.Side, Yaw = r.Yaw }); break;
        }
    }

    int AtRank(int rank) { for (var i = 0; i < State.Racers.Length; i++) if (State.Racers[i].Rank == rank) return i; return -1; }
    int AheadOf(in Racer r) => r.Rank > 1 ? AtRank(r.Rank - 1) : -1;
    int Behind(in Racer r) => AtRank(r.Rank + 1);

    void Launch(Shot shot)
    {
        shot.S = Course.Repeat(shot.S);
        shot.Position = Course.At(shot.S, shot.Side);
        var shots = State.Shots;
        var slot = Array.FindIndex(shots, static x => x.Kind is ShotKind.None);
        // 空きが無ければ、いちばん古い干し草ロールと入れ替える
        if (slot < 0)
            for (var i = 0; i < shots.Length; i++)
                if (shots[i].Kind is ShotKind.HayRoll && (slot < 0 || shots[i].Age > shots[slot].Age)) slot = i;
        if (slot >= 0) shots[slot] = shot;
    }

    /// <summary>前にいる羊を、みんな驚かせる。</summary>
    void Ring(int by, in Racer r)
    {
        var from = Progress(r);
        for (var i = 0; i < State.Racers.Length; i++)
        {
            ref var x = ref State.Racers[i];
            if (i == by || x.Finished || Progress(x) - from is < 0 || Progress(x) - from > Rules.BellRange || !Vulnerable(i, ref x, by)) continue;
            (x.Startle, x.Invuln, x.Boost) = (Rules.StartleFrames, Rules.InvulnFrames, 0);
            StopDrift(ref x);
            Emit(RaceEventKind.Startle, i, 0, by);
        }
    }

    void Shots(Span<Racer> racers)
    {
        foreach (ref var x in State.Shots.AsSpan())
        {
            if (x.Kind is ShotKind.None) continue;
            x.Age++;
            if (--x.Life <= 0) { x.Kind = ShotKind.None; continue; }
            switch (x.Kind)
            {
                case ShotKind.Clippers: Clippers(ref x, racers); break;
                case ShotKind.HayRoll: HayRoll(ref x, racers); break;
                case ShotKind.Dog: Dog(ref x, racers); break;
            }
        }
    }

    /// <summary>出した本人には、手元を離れるまで当たらない。</summary>
    static bool Touches(in Shot x, int i, in Racer r, float reach) =>
        (i != x.Owner || x.Age > 40) && MathF.Abs(r.Position.Y - x.Position.Y) < 1.5f && Flat(r.Position - x.Position).LengthSquared() < reach * reach;

    void Clippers(ref Shot x, Span<Racer> racers)
    {
        // 遠い間は道に沿って飛び、近づいたら狙った羊へ曲がる
        var goal = Course.At(x.S + (Vector3.Dot(Course.Forward(x.S), new(MathF.Sin(x.Yaw), 0, MathF.Cos(x.Yaw))) >= 0 ? 9 : -9), x.Side * 0.8f);
        if (x.Target >= 0 && Flat(racers[x.Target].Position - x.Position).Length() is < 24 and var near)
            goal = racers[x.Target].Position + Velocity(racers[x.Target]) * MathF.Min(0.4f, near / Rules.ClipperSpeed);
        var to = goal - x.Position;
        var turn = Steering.WrapAngle(MathF.Atan2(to.X, to.Z) - x.Yaw);
        x.Yaw += Math.Clamp(turn, -Rules.ClipperTurn * Dt, Rules.ClipperTurn * Dt);
        x.Position += new Vector3(MathF.Sin(x.Yaw), 0, MathF.Cos(x.Yaw)) * (Rules.ClipperSpeed * Dt);
        var spot = Course.Project(x.Position, x.S);
        (x.S, x.Side) = (spot.S, spot.Side);
        if (MathF.Abs(x.Side) > Course.Half(x.S) + Rules.Shoulder) { x.Kind = ShotKind.None; return; }
        x.Position.Y = Course.Ground(x.S, x.Side);
        for (var i = 0; i < racers.Length; i++)
        {
            ref var r = ref racers[i];
            if (!Touches(x, i, r, 1.7f)) continue;
            x.Kind = ShotKind.None;
            if (!Vulnerable(i, ref r, x.Owner)) return;
            (r.Shorn, r.Stumble, r.Invuln, r.Boost) = (Rules.ShornFrames, Rules.StumbleFrames, Rules.InvulnFrames, 0);
            r.Speed *= 0.6f;
            StopDrift(ref r);
            Emit(RaceEventKind.Shear, i, 0, x.Owner);
            return;
        }
        // 干し草ロールに当たると相打ち
        foreach (ref var other in State.Shots.AsSpan())
            if (other.Kind is ShotKind.HayRoll && Flat(other.Position - x.Position).LengthSquared() < 2.6f) { (x.Kind, other.Kind) = (ShotKind.None, ShotKind.None); return; }
    }

    void HayRoll(ref Shot x, Span<Racer> racers)
    {
        x.S = Course.Repeat(x.S - Rules.RollSpeed * Math.Clamp(1.4f - x.Age / 300f, 0, 1) * Dt);
        x.Position = Course.At(x.S, x.Side);
        for (var i = 0; i < racers.Length; i++)
        {
            if (!Touches(x, i, racers[i], 1.8f)) continue;
            x.Kind = ShotKind.None;
            Emit(RaceEventKind.BaleBreak, i, -1);
            if (!racers[i].Ramming) Knock(i, ref racers[i], x.Owner);
            return;
        }
    }

    void Dog(ref Shot x, Span<Racer> racers)
    {
        if (x.Target < 0 || racers[x.Target].Finished) { x.Kind = ShotKind.None; return; }
        // 走っている間に先頭が入れ替わったら、新しい先頭を追う
        if (racers[x.Target].Rank != 1 && AtRank(1) is >= 0 and var lead && lead != x.Owner && !racers[lead].Finished) x.Target = lead;
        ref var goal = ref racers[x.Target];
        var gap = Course.Wrap(goal.S - x.S, Course.Length);
        if (gap < 0 && gap > -6) gap = 0;
        else if (gap < 0) gap += Course.Length;
        var before = gap;
        x.S = Course.Repeat(x.S + MathF.Min(gap, Rules.DogSpeed * Dt));
        x.Side += Math.Clamp((gap < 40 ? goal.Side : 0) - x.Side, -7 * Dt, 7 * Dt);
        x.Position = Course.At(x.S, x.Side);
        x.Yaw = Course.Yaw(x.S);
        if (before > 30 && gap - Rules.DogSpeed * Dt <= 30) Emit(RaceEventKind.DogNear, x.Target);
        if (gap > 2.2f) return;
        var target = x.Target;
        x.Kind = ShotKind.None;
        Knock(target, ref goal, x.Owner);
    }
}
