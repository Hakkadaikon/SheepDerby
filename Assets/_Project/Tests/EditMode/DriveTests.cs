using System;
using NUnit.Framework;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Race;

namespace SheepDerby.Tests;

public sealed class DriveTests
{
    [Test]
    public void 踏み続けると最高速に届き_超えない()
    {
        var lab = new Lab(1).Hold(0, Buttons.Accel);
        lab.Put(0, 5);
        lab.Run(150);
        var top = lab.Rules.TopSpeed * Lab.Balance.Rider(0).Speed;
        Assert.That(lab[0].Speed, Is.InRange(top * 0.85f, top * 1.001f));
    }

    [Test]
    public void 離すと遅くなり_ブレーキはもっと早く止まる()
    {
        float After(Buttons b) { var lab = new Lab(1).Put(0, 5, 0, 20).Hold(0, b); lab.Run(40); return lab[0].Speed; }
        Assert.That(After(Buttons.None), Is.LessThan(20));
        Assert.That(After(Buttons.Brake), Is.LessThan(After(Buttons.None)));
    }

    [Test]
    public void 右に切ると右へ曲がる()
    {
        var lab = new Lab(1).Put(0, 5, 0, 15).Hold(0, Buttons.Accel, 1);
        lab.Run(20);
        Assert.That(lab[0].Side, Is.GreaterThan(0.2f));
    }

    [Test]
    public void 草地では遅くなる()
    {
        var lab = new Lab(1).Put(0, 5, 8.5f, 20).Hold(0, Buttons.Accel);
        lab.Run(50);
        Assert.That(lab[0].Speed, Is.LessThan(lab.Rules.TopSpeed * 0.75f));
    }

    [Test]
    public void 柵の外へは出られない()
    {
        var lab = new Lab(1).Put(0, 5, 0, 24).Hold(0, Buttons.Accel, 1);
        var hits = lab.Run(240, RaceEventKind.Wall);
        Assert.That(hits, Is.GreaterThan(0));
        Assert.That(MathF.Abs(lab[0].Side), Is.LessThanOrEqualTo(lab.Sim.Course.Half(lab[0].S) + lab.Rules.Shoulder));
    }

    [Test]
    public void ドリフトは普通より鋭く曲がり_長いほど大きく加速する()
    {
        float Turned(Buttons b)
        {
            var lab = new Lab(1).Put(0, 20, 0, 22).Hold(0, b | Buttons.Accel, 1);
            var (yaw, total) = (lab[0].Yaw, 0f);
            for (var t = 0; t < 60; t++) { lab.Run(1); lab[0].Position = lab.Sim.Course.At(20, 0); total += Steering.WrapAngle(lab[0].Yaw - yaw); yaw = lab[0].Yaw; }
            return total;
        }
        Assert.That(Turned(Buttons.Drift), Is.GreaterThan(Turned(0) * 1.1f));

        int Boost(int ticks)
        {
            var lab = new Lab(1).Put(0, 20, 0, 22).Hold(0, Buttons.Accel | Buttons.Drift, 0.5f);
            for (var t = 0; t < ticks; t++)
            {
                lab.Run(1);
                lab.Put(0, 20, 0, 22); // 道から外れないように戻し続ける
            }
            lab.Hold(0, Buttons.Accel).Run(1);
            return lab[0].Boost;
        }
        Assert.That(Boost(20), Is.Zero);
        Assert.That(Boost(200), Is.GreaterThan(Boost(80)));
        Assert.That(Boost(80), Is.GreaterThan(0));
    }

    [Test]
    public void 手元の人だけ_ほかより少し速い()
    {
        var sim = new Simulation(Lab.Balance, new(CourseId.SiloFarm, [0, 0], 3, 7, Player: 1));
        var inputs = new PlayerInput[2];
        while (sim.State.Phase is RacePhase.Countdown) sim.Step(inputs);
        (inputs[0], inputs[1]) = (PlayerInput.From(0, Buttons.Accel), PlayerInput.From(0, Buttons.Accel));
        for (var t = 0; t < 90; t++) sim.Step(inputs);
        Assert.That(sim.State.Racers[1].Speed / sim.State.Racers[0].Speed, Is.InRange(1.03f, 1.15f));
    }

    [Test]
    public void ジャンプ台で飛んで着地する()
    {
        var lab = new Lab(1);
        var ramp = lab.Sim.Course.Ramps[0].Area;
        lab.Put(0, ramp.S - 8, ramp.Side, 24).Hold(0, Buttons.Accel);
        var (jumped, landed) = (0, 0);
        for (var t = 0; t < 120; t++) { lab.Run(1); foreach (var e in lab.Sim.Events) { if (e.Kind is RaceEventKind.Jump) jumped++; if (e.Kind is RaceEventKind.Land) landed++; } }
        Assert.That(jumped, Is.EqualTo(1));
        Assert.That(landed, Is.GreaterThanOrEqualTo(1));
    }

    [Test]
    public void 合図に合わせて踏むと飛び出し_早すぎると出遅れる()
    {
        Racer After(int held)
        {
            var lab = new Lab(1, go: false);
            for (var t = 1; t <= lab.Rules.CountdownFrames; t++) lab.Hold(0, t > lab.Rules.CountdownFrames - held ? Buttons.Accel : 0).Run(1);
            lab.Hold(0, Buttons.Accel).Run(30);
            return lab[0];
        }
        var (good, late, early) = (After(40), After(0), After(200));
        Assert.That(good.Speed, Is.GreaterThan(late.Speed));
        Assert.That(late.Speed, Is.GreaterThan(early.Speed));
    }

    [Test]
    public void 周を数え_逆走では増えない()
    {
        var lab = new Lab(1);
        lab.Put(0, lab.Sim.Course.Length - 3, 0, 20);
        lab.Hold(0, Buttons.Accel);
        Assert.That(lab.Run(30, RaceEventKind.Lap), Is.EqualTo(1));
        Assert.That(lab[0].Lap, Is.EqualTo(2));
        lab[0].Yaw += MathF.PI;
        lab.Run(60);
        Assert.That(lab[0].Lap, Is.EqualTo(1));
        lab[0].Yaw += MathF.PI;
        lab.Run(90);
        Assert.That(lab[0].Lap, Is.EqualTo(2));
    }

    [Test]
    public void 規定の周を走り切るとゴールになる()
    {
        var lab = new Lab(1, laps: 1);
        lab.Put(0, lab.Sim.Course.Length - 3, 0, 20).Hold(0, Buttons.Accel);
        Assert.That(lab.Run(30, RaceEventKind.Finish), Is.EqualTo(1));
        Assert.That(lab.Sim.State.Phase, Is.EqualTo(RacePhase.Finished));
    }
}
