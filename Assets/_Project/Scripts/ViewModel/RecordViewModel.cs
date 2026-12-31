using System;
using System.Collections.Generic;
using R3;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;
using SheepDerby.Model.Settings;

namespace SheepDerby.ViewModel;

/// <summary>タイムアタックの記録。コースごとに、いちばん速い走りを操作ごと残す。</summary>
public sealed class RecordViewModel(ISettingsStore store)
{
    readonly Records records = store.LoadRecords();
    readonly List<short> inputs = [];

    /// <summary>記録が変わった。</summary>
    public Subject<Unit> Changed { get; } = new();

    public Record Best(int course) => Array.Find(records.Items, x => x.Course == course);

    public void Begin() => inputs.Clear();
    public void Add(PlayerInput input) => inputs.Add(Pack(input));

    static short Pack(PlayerInput x) => (short)(x.Steer << 8 | (byte)x.Buttons);
    public static PlayerInput Unpack(short x) => new((sbyte)(x >> 8), (Buttons)(byte)x);

    /// <summary>新記録なら保存して true。</summary>
    public bool Submit(RaceSession session)
    {
        ref readonly var r = ref session.State.Racers[session.LocalPlayer];
        var course = (int)session.Config.Course;
        var old = Best(course);
        if (!r.Finished || old is not null && old.Total <= r.FinishTick) return false;
        var next = new Record { Course = course, Rider = r.Rider, Total = r.FinishTick, BestLap = r.BestLap, Inputs = [.. inputs], BalanceHash = session.Simulation.Balance.Hash };
        records.Items = [.. Array.FindAll(records.Items, x => x.Course != course), next];
        store.SaveRecords(records);
        Changed.OnNext(Unit.Default);
        return true;
    }
}

/// <summary>記録した操作をもう一度流す。</summary>
public sealed class ReplayInputSource(short[] inputs) : IInputSource
{
    public bool TryGet(int tick, Simulation simulation, out PlayerInput input)
    {
        input = tick < inputs.Length ? RecordViewModel.Unpack(inputs[tick]) : default;
        return true;
    }
}
