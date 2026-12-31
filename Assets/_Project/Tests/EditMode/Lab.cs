using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Cpu;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;

namespace SheepDerby.Tests;

/// <summary>レースのテストを1行で書くための道具。</summary>
sealed class Lab
{
    static BalanceSet balance;
    public static BalanceSet Balance => balance ??= Load();

    static BalanceSet Load([CallerFilePath] string here = "")
    {
        var root = Path.Combine(Path.GetDirectoryName(here)!, "../../../StreamingAssets/Balance");
        string Read(string name) => File.ReadAllText(Path.Combine(root, name + ".csv"));
        return new(Read("riders"), Read("items"), Read("cpu"), Read("rules"));
    }

    public readonly Simulation Sim;
    public readonly PlayerInput[] Inputs;
    public Lab(int racers = 2, CourseId course = CourseId.SiloFarm, int laps = 3, uint seed = 7, bool go = true)
    {
        Sim = new(Balance, new(course, [.. Enumerable.Range(0, racers)], laps, seed));
        Inputs = new PlayerInput[racers];
        if (go) while (Sim.State.Phase is RacePhase.Countdown) Sim.Step(Inputs);
    }

    public Rules Rules => Balance.Rules;
    public ref Racer this[int i] => ref Sim.State.Racers[i];

    /// <summary>走者を道の上に、道の向きで置く。</summary>
    public Lab Put(int i, float s, float side = 0, float speed = 0)
    {
        ref var r = ref this[i];
        (r.S, r.Side, r.Speed, r.Yaw, r.Position, r.Lap) = (s, side, speed, Sim.Course.Yaw(s), Sim.Course.At(s, side), Math.Max(1, r.Lap));
        return this;
    }

    public Lab Hold(int i, Buttons buttons, float steer = 0) { Inputs[i] = PlayerInput.From(steer, buttons); return this; }

    /// <summary>進めながら、起きたことを数える。</summary>
    public int Run(int ticks, RaceEventKind kind = RaceEventKind.End, int racer = -1)
    {
        var count = 0;
        for (var t = 0; t < ticks; t++)
        {
            Sim.Step(Inputs);
            foreach (var e in Sim.Events) if (e.Kind == kind && (racer < 0 || e.Racer == racer)) count++;
        }
        return count;
    }

    /// <summary>アイテムを持たせて使わせる。</summary>
    public Lab Use(int i, ItemId item)
    {
        (this[i].Item, this[i].Uses) = (item, 1);
        Hold(i, Buttons.Item).Run(1);
        Hold(i, Buttons.None);
        return this;
    }

    public static RaceSession CpuRace(CourseId course, int[] levels, uint seed, int laps = 3, int[] riders = null)
    {
        var sources = new IInputSource[levels.Length];
        for (var i = 0; i < sources.Length; i++) sources[i] = new CpuInputSource(i, -1, Balance.Cpu(levels[i]), seed + (uint)i);
        return new(Balance, new(course, riders ?? [.. Enumerable.Range(0, levels.Length)], laps, seed), sources, 0);
    }
}
