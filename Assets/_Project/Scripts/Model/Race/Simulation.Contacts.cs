using System;
using System.Numerics;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;

namespace SheepDerby.Model.Race;

/// <summary>ぶつかり合い。体当たり、頭突き、道の上の物。</summary>
public sealed partial class Simulation
{
    void TryRam(int i, ref Racer r)
    {
        if (r.RamWait > 0 || r.Stamina < Rules.RamCost) return;
        r.Stamina -= Rules.RamCost;
        (r.RamTicks, r.RamWait, r.RamHits) = (Rules.RamFrames, Rules.RamFrames + Rules.RamCooldown, 0);
        Emit(RaceEventKind.Ram, i);
    }

    static Vector3 Flat(Vector3 v) => new(v.X, 0, v.Z);

    void Collide(Span<Racer> racers)
    {
        var rules = Rules;
        for (var i = 0; i < racers.Length; i++)
            for (var k = i + 1; k < racers.Length; k++)
            {
                ref Racer a = ref racers[i], b = ref racers[k];
                if (MathF.Abs(a.Position.Y - b.Position.Y) > 1.6f) continue;
                var to = Flat(b.Position - a.Position);
                var distance = to.Length();
                if (distance > rules.RamReach + 1) continue;
                var n = distance > 0.001f ? to / distance : Course.Right(a.S);
                // 番号の若い側が有利にならないよう、両方の頭突きを見てから当てる
                bool ab = CanRam(a, b, n, distance, k), ba = CanRam(b, a, -n, distance, i);
                if (ab && ba) { Clash(i, ref a, k, ref b, n); continue; }
                if (ab) RamHit(i, ref a, k, ref b);
                if (ba) RamHit(k, ref b, i, ref a);
                Shove(i, ref a, k, ref b, n, distance);
            }

        bool CanRam(in Racer from, in Racer to, Vector3 n, float distance, int target)
        {
            if (!from.Ramming || (from.RamHits & 1 << target) != 0 || distance > rules.RamReach) return false;
            var forward = new Vector3(MathF.Sin(from.Yaw), 0, MathF.Cos(from.Yaw));
            return Vector3.Dot(forward, n) > 0.25f;
        }
    }

    /// <summary>頭突きどうしは、互いに弾かれて終わる。</summary>
    void Clash(int i, ref Racer a, int k, ref Racer b, Vector3 n)
    {
        a.RamHits |= (byte)(1 << k); b.RamHits |= (byte)(1 << i);
        a.Push -= n * Rules.BumpPush; b.Push += n * Rules.BumpPush;
        (a.RamTicks, b.RamTicks) = (0, 0);
        Emit(RaceEventKind.Bump, i, 10, k);
    }

    void RamHit(int i, ref Racer a, int k, ref Racer b)
    {
        a.RamHits |= (byte)(1 << k);
        if (b.Golden > 0) { Emit(RaceEventKind.Block, k, 0, i); a.Push -= Flat(b.Position - a.Position) * 2; return; }
        if (b.Invuln > 0) return;
        // 相手のいる側の真横へ飛ばす。後ろから押して助けてしまわないように
        var right = new Vector3(MathF.Cos(a.Yaw), 0, -MathF.Sin(a.Yaw));
        var side = Vector3.Dot(b.Position - a.Position, right) >= 0 ? 1 : -1;
        var weight = Balance.Rider(a.Rider).Weight / Balance.Rider(b.Rider).Weight;
        b.Push += right * (side * Rules.RamPush * Math.Clamp(weight, 0.7f, 1.4f));
        b.Speed *= 0.72f;
        (b.Stumble, b.Invuln) = (Rules.StumbleFrames, Rules.InvulnFrames / 2);
        StopDrift(ref b);
        Emit(RaceEventKind.RamHit, i, 0, k);
    }

    void Shove(int i, ref Racer a, int k, ref Racer b, Vector3 n, float distance)
    {
        var gap = Rules.Radius * 2 - distance;
        if (gap <= 0) return;
        float wa = Balance.Rider(a.Rider).Weight, wb = Balance.Rider(b.Rider).Weight, share = wb / (wa + wb);
        a.Position -= n * (gap * share);
        b.Position += n * (gap * (1 - share));
        // 無敵の羊に触れたら、触れた側が転ぶ
        if (a.Golden > 0 && b.Golden <= 0) Knock(k, ref b, i);
        else if (b.Golden > 0 && a.Golden <= 0) Knock(i, ref a, k);
        var va = Velocity(a) + a.Push;
        var vb = Velocity(b) + b.Push;
        var closing = Vector3.Dot(va - vb, n);
        if (closing <= 0.8f) return;
        var push = MathF.Min(Rules.BumpPush, closing * 0.8f);
        a.Push -= n * (push * share);
        b.Push += n * (push * (1 - share));
        // 押し合いが続く間、毎フレーム音や火花を出さない
        if (closing <= 2 || State.Tick - Math.Max(a.BumpTick, b.BumpTick) < 24) return;
        a.BumpTick = b.BumpTick = State.Tick;
        Emit(RaceEventKind.Bump, i, (int)closing, k);
    }

    static Vector3 Velocity(in Racer r) => new Vector3(MathF.Sin(r.Yaw), 0, MathF.Cos(r.Yaw)) * r.Speed;

    /// <summary>転ばせる。無敵なら何も起きない。</summary>
    bool Knock(int i, ref Racer r, int by)
    {
        if (!Vulnerable(i, ref r, by)) return false;
        r.Speed *= Rules.SpinKeep;
        (r.Spin, r.Invuln, r.Boost, r.RamTicks) = (Rules.SpinFrames, Rules.SpinFrames + Rules.InvulnFrames, 0, 0);
        StopDrift(ref r);
        Emit(RaceEventKind.Spin, i, 0, by);
        return true;
    }

    bool Vulnerable(int i, ref Racer r, int by)
    {
        if (r.Golden > 0) { Emit(RaceEventKind.Block, i, 0, by); return false; }
        return r.Invuln <= 0;
    }

    void Obstacles(Span<Racer> racers)
    {
        var (state, course, length) = (State, Course, Course.Length);
        for (var b = 0; b < state.Boxes.Length; b++) Count(ref state.Boxes[b]);
        for (var b = 0; b < state.Bales.Length; b++) Count(ref state.Bales[b]);
        for (var i = 0; i < racers.Length; i++)
        {
            ref var r = ref racers[i];
            var height = r.Position.Y - course.Ground(r.S, r.Side);
            // ---- アイテム箱 ----
            for (var b = 0; b < state.Boxes.Length; b++)
            {
                if (state.Boxes[b] > 0 || height > 2.4f || !Near(r, course.Boxes[b], 1.5f)) continue;
                state.Boxes[b] = Rules.BoxRespawn;
                Emit(RaceEventKind.Box, i, b);
                if (r is { Item: ItemId.None, Roulette: 0, Finished: false }) r.Roulette = Rules.RouletteFrames;
            }
            // ---- 踏む物 ----
            var mud = false;
            if (!r.Air)
            {
                foreach (var x in course.Muds) mud |= x.Contains(r.S, r.Side, length);
                foreach (var x in course.Clovers)
                    if (x.Contains(r.S, r.Side, length) && r.Boost < Rules.CloverFrames - 8) GiveBoost(i, ref r, BoostKind.Clover, Rules.CloverFrames);
            }
            if (mud && !r.InMud) Emit(RaceEventKind.MudIn, i);
            r.InMud = mud;
            // ---- ぶつかる物 ----
            for (var b = 0; b < state.Bales.Length; b++)
            {
                if (state.Bales[b] > 0 || height > 1.3f || !Near(r, course.Bales[b], 1.7f)) continue;
                state.Bales[b] = Rules.BaleRespawn;
                Emit(RaceEventKind.BaleBreak, i, b);
                if (r.Golden > 0 || r.Ramming) continue; // 頭突きなら速さを落とさずに突き破れる
                r.Speed *= 0.5f;
                r.Boost = 0;
                StopDrift(ref r);
            }
            foreach (var x in course.Movers)
            {
                var at = x.At(state.Tick);
                if (height > x.Radius * 1.4f || !Near(r, at, x.Radius + 0.75f) || r.Golden > 0 && !Vulnerable(i, ref r, -1)) continue;
                var away = Flat(r.Position - course.At(at));
                if (away.LengthSquared() < 0.01f) away = course.Right(r.S);
                r.Position += Vector3.Normalize(away) * 0.12f;
                if (r.Invuln > 0) continue;
                Emit(RaceEventKind.MoverHit, i, (int)x.Kind);
                if (x.Kind is MoverKind.BigRoll) { Knock(i, ref r, -1); continue; }
                r.Push += Vector3.Normalize(away) * 6;
                r.Speed *= x.Kind is MoverKind.Tractor ? 0.35f : 0.6f;
                (r.Stumble, r.Invuln, r.Boost) = (Rules.StumbleFrames, Rules.InvulnFrames / 2, 0);
                StopDrift(ref r);
            }
        }
    }

    bool Near(in Racer r, Spot at, float reach)
    {
        var d = Course.Wrap(r.S - at.S, Course.Length);
        return MathF.Abs(d) < reach + 4 && Flat(r.Position - Course.At(at)).LengthSquared() < reach * reach;
    }

    /// <summary>前の羊のすぐ後ろに付き続けると、引っ張られて加速する。</summary>
    void Slipstream(Span<Racer> racers)
    {
        for (var i = 0; i < racers.Length; i++)
        {
            ref var r = ref racers[i];
            var pulled = false;
            if (r is { Boost: 0, Helpless: false, Drifting: false } && r.Speed > Rules.TopSpeed * 0.75f)
                for (var k = 0; k < racers.Length && !pulled; k++)
                {
                    if (k == i) continue;
                    var ahead = Course.Wrap(racers[k].S - r.S, Course.Length);
                    pulled = ahead > 2 && ahead < Rules.SlipDistance && MathF.Abs(racers[k].Side - r.Side) < 1.5f && racers[k].Speed > Rules.TopSpeed * 0.6f;
                }
            r.Slip = pulled ? r.Slip + 1 : Math.Max(0, r.Slip - 3);
            if (r.Slip < Rules.SlipFrames) continue;
            r.Slip = 0;
            GiveBoost(i, ref r, BoostKind.Slip, Rules.SlipBoost);
        }
    }
}
