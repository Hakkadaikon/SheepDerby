using System;
using System.Linq;
using NUnit.Framework;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;

namespace SheepDerby.Tests;

public sealed class RaceTests
{
    static RaceState Finish(RaceSession race)
    {
        for (var t = 0; t < 60 * 60 * 8 && race.State.Phase is not RacePhase.Finished; t++) race.TryStep();
        Assert.That(race.State.Phase, Is.EqualTo(RacePhase.Finished), "レースが終わらない");
        return race.State;
    }

    [Test]
    public void どのコースでも_どの強さのCPUも走り切る([Values] CourseId course, [Values(1, 3, 5)] int level)
    {
        var state = Finish(Lab.CpuRace(course, [.. Enumerable.Repeat(level, 8)], 11));
        var seconds = state.Racers.Select(static x => x.FinishTick / 60f).OrderBy(static x => x).ToArray();
        TestContext.Out.WriteLine($"{course} 強さ{level}: {string.Join(" ", seconds.Select(static x => x.ToString("F1")))}");
        Assert.That(state.Racers.Select(static x => x.Rank).OrderBy(static x => x), Is.EqualTo(Enumerable.Range(1, 8)));
        Assert.That(seconds[0], Is.InRange(60, 160));
        Assert.That(seconds[^1] - seconds[0], Is.LessThan(45), "差が開きすぎる");
    }

    [Test]
    public void 強いCPUほど前でゴールする()
    {
        var (weak, strong) = (0f, 0f);
        for (var seed = 1u; seed <= 6; seed++)
        {
            var state = Finish(Lab.CpuRace((CourseId)(seed % 3), [1, 5, 1, 5, 1, 5, 1, 5], seed));
            weak += state.Racers.Where(static (_, i) => i % 2 == 0).Sum(static x => x.Rank);
            strong += state.Racers.Where(static (_, i) => i % 2 == 1).Sum(static x => x.Rank);
        }
        Assert.That(strong, Is.LessThan(weak * 0.75f));
    }

    [Test]
    public void 同じ種と操作なら同じ結果になる()
    {
        uint Run()
        {
            var race = Lab.CpuRace(CourseId.GrainRoad, [3, 3, 3, 3], 5);
            for (var t = 0; t < 2400; t++) race.TryStep();
            return race.Simulation.Checksum();
        }
        Assert.That(Run(), Is.EqualTo(Run()));
    }

    [Test]
    public void 保存した状態から同じ続きを走れる()
    {
        var race = Lab.CpuRace(CourseId.SiloFarm, [3, 3, 3], 5);
        for (var t = 0; t < 900; t++) race.TryStep();
        var copy = new Simulation(Lab.Balance, race.Config);
        copy.Load(race.Simulation.Save());
        for (var t = 0; t < 600; t++) { race.TryStep(); copy.Step(race.LastInputs); }
        Assert.That(copy.Checksum(), Is.EqualTo(race.Simulation.Checksum()));
    }

    [Test]
    public void 操作が届くまで進まない()
    {
        var race = new RaceSession(Lab.Balance, new(CourseId.SiloFarm, [0], 1, 1), [new Late()], 0);
        Assert.That(race.TryStep(), Is.False);
        Assert.That(race.State.Tick, Is.Zero);
    }

    sealed class Late : IInputSource
    {
        public bool TryGet(int tick, Simulation simulation, out PlayerInput input) { input = default; return false; }
    }

    [Test, Explicit("調整用の集計")]
    public void 乗り手ごとの勝ちやすさ()
    {
        var sum = new float[8];
        const int races = 48;
        for (var seed = 1u; seed <= races; seed++)
        {
            int[] riders = [.. Enumerable.Range(0, 8).Select(i => (i + (int)seed) % 8)];
            var state = Finish(Lab.CpuRace((CourseId)(seed % 3), [.. Enumerable.Repeat(4, 8)], seed, riders: riders));
            foreach (var x in state.Racers) sum[x.Rider] += x.Rank;
        }
        for (var i = 0; i < 8; i++) TestContext.Out.WriteLine($"{Lab.Balance.Rider(i).Name}: 平均 {sum[i] / races:F2} 位");
    }
}
