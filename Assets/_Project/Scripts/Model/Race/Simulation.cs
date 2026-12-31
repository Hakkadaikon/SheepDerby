using System;
using System.Collections.Generic;
using System.Numerics;
using MemoryPack;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;

namespace SheepDerby.Model.Race;

/// <summary>
/// レースの計算。毎秒60回の固定刻みで、全員の操作だけから次の状態を決める。
/// 時計も Unity も見ず、乱数の種も状態に含める。
/// </summary>
public sealed partial class Simulation
{
    public const int TicksPerSecond = 60;
    public const float Dt = 1f / TicksPerSecond;
    const int MaxShots = 24;

    readonly List<RaceEvent> events = [];
    readonly int[] order;

    public Simulation(BalanceSet balance, RaceConfig config)
    {
        (Balance, Config, Course) = (balance, config, CourseCatalog.Get(config.Course));
        var racers = new Racer[config.Riders.Length];
        order = new int[racers.Length];
        for (var i = 0; i < racers.Length; i++)
        {
            // 2列で互い違いに並ぶ
            var s = Course.Length - 5 - i * 2.6f;
            var side = i % 2 == 0 ? -2.2f : 2.2f;
            if (config.TimeAttack) side = 0;
            racers[i] = new()
            {
                Rider = config.Riders[i], S = s, Side = side, Position = Course.At(s, side), Yaw = Course.Yaw(s), Rank = i + 1, Stamina = Rules.StaminaMax,
                Item = config.TimeAttack ? ItemId.Hay : ItemId.None, Uses = config.TimeAttack ? 3 : 0,
            };
        }
        State = new()
        {
            Seed = config.Seed == 0 ? 1 : config.Seed, Racers = racers, Shots = new Shot[MaxShots],
            Boxes = new int[config.TimeAttack ? 0 : Course.Boxes.Length], Bales = new int[Course.Bales.Length],
        };
    }

    public BalanceSet Balance { get; set; }
    public RaceConfig Config { get; }
    public Course Course { get; }
    public RaceState State { get; private set; }
    /// <summary>直前の1フレームに起きたこと。</summary>
    public IReadOnlyList<RaceEvent> Events => events;
    Rules Rules => Balance.Rules;

    public byte[] Save() => MemoryPackSerializer.Serialize(State);
    public void Load(byte[] data) => State = MemoryPackSerializer.Deserialize<RaceState>(data) ?? throw new InvalidOperationException("状態を読めません");

    /// <summary>通信相手と状態がずれていないかを確かめる値。</summary>
    public uint Checksum()
    {
        var hash = 2166136261u;
        foreach (var b in Save()) hash = (hash ^ b) * 16777619u;
        return hash;
    }

    void Emit(RaceEventKind kind, int racer, int value = 0, int other = -1) => events.Add(new(kind, racer, other, value, racer < 0 ? default : State.Racers[racer].Position));

    /// <summary>0 以上 1 未満。</summary>
    float Random()
    {
        var x = State.Seed;
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        State.Seed = x;
        return (x >> 8) / 16777216f;
    }

    /// <summary>スタートからの道のりの合計。</summary>
    public float Progress(in Racer r) => (r.Lap - 1) * Course.Length + r.S;

    public void Step(ReadOnlySpan<PlayerInput> inputs)
    {
        events.Clear();
        var s = State;
        s.Tick++;
        s.PhaseTick++;
        if (s.Phase is RacePhase.Countdown)
        {
            Countdown(inputs);
            return;
        }
        var racers = s.Racers.AsSpan();
        for (var i = 0; i < racers.Length; i++) Drive(i, ref racers[i], racers[i].Finished ? Cruise(racers[i]) : inputs[i]);
        Collide(racers);
        for (var i = 0; i < racers.Length; i++) Settle(i, ref racers[i]);
        Obstacles(racers);
        Slipstream(racers);
        Shots(racers);
        Rank(racers);
        CheckEnd(racers);
    }

    void Countdown(ReadOnlySpan<PlayerInput> inputs)
    {
        var (s, left) = (State, Rules.CountdownFrames - State.PhaseTick);
        for (var i = 0; i < inputs.Length; i++)
        {
            ref var r = ref s.Racers[i];
            r.Revving = inputs[i].Has(Buttons.Accel) ? r.Revving + 1 : 0;
            r.Before = inputs[i].Buttons;
        }
        if (left > 0)
        {
            if (left % TicksPerSecond == 0 && left / TicksPerSecond is <= 3 and var n) Emit(RaceEventKind.Count, -1, n);
            return;
        }
        (s.Phase, s.PhaseTick, s.StartTick) = (RacePhase.Racing, 0, s.Tick);
        Emit(RaceEventKind.Go, -1);
        for (var i = 0; i < inputs.Length; i++)
        {
            ref var r = ref s.Racers[i];
            if (r.Revving > Rules.StartDashEarly) { r.Stumble = Rules.StumbleFrames * 2; Emit(RaceEventKind.StartFail, i); }
            else if (r.Revving >= Rules.StartDashLate) { r.Speed = Rules.TopSpeed * 0.7f; GiveBoost(i, ref r, BoostKind.Start, Rules.DriftBoost2); Emit(RaceEventKind.StartDash, i); }
        }
    }

    /// <summary>ゴールした後は、道の真ん中を流して走る。</summary>
    PlayerInput Cruise(in Racer r)
    {
        var (steer, _) = Steering.Toward(Course, r, 12, r.Side * 0.6f, Rules);
        return PlayerInput.From(steer, r.Speed < Rules.TopSpeed * 0.55f ? Buttons.Accel : Buttons.None);
    }

    void Rank(Span<Racer> racers)
    {
        for (var i = 0; i < order.Length; i++) order[i] = i;
        // 人数が少なく、ほとんど並び終わっているので挿入で足りる。同じなら番号順のまま
        for (var i = 1; i < order.Length; i++)
            for (var k = i; k > 0 && Ahead(racers[order[k]], racers[order[k - 1]]); k--) (order[k], order[k - 1]) = (order[k - 1], order[k]);
        for (var i = 0; i < order.Length; i++)
        {
            ref var r = ref racers[order[i]];
            if (i + 1 < r.Rank && !r.Finished && State.RaceTick > 120)
                Emit(RaceEventKind.Overtake, order[i], i + 1, i + 1 < order.Length ? order[i + 1] : -1);
            r.Rank = i + 1;
        }

        bool Ahead(in Racer a, in Racer b) => (a.Finished, b.Finished) switch
        {
            (true, true) => a.FinishTick < b.FinishTick,
            (true, false) => true,
            (false, true) => false,
            _ => Progress(a) > Progress(b),
        };
    }

    void CheckEnd(Span<Racer> racers)
    {
        var s = State;
        if (s.Phase is not RacePhase.Racing) return;
        if (s.Finishers == 0) { s.PhaseTick = 0; return; }
        // 1着が決まってから数える
        if (s.Finishers < racers.Length && s.PhaseTick < Rules.FinishWait) return;
        // 残りは、いまの順位のまま時間を見積もって終える
        for (var i = 0; i < order.Length; i++)
        {
            ref var r = ref racers[order[i]];
            if (r.Finished) continue;
            var left = Config.Laps * Course.Length - Progress(r);
            r.FinishTick = Math.Max(s.RaceTick + (int)(left / (Rules.TopSpeed * 0.95f) * TicksPerSecond), s.RaceTick + 1);
            if (i > 0) r.FinishTick = Math.Max(r.FinishTick, racers[order[i - 1]].FinishTick + 1);
            s.Finishers++;
        }
        (s.Phase, s.PhaseTick) = (RacePhase.Finished, 0);
        Emit(RaceEventKind.End, -1);
    }
}
