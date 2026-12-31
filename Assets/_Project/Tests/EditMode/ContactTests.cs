using System;
using NUnit.Framework;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Race;

namespace SheepDerby.Tests;

public sealed class ContactTests
{
    [Test]
    public void 羊どうしは重ならない()
    {
        var lab = new Lab().Put(0, 20, -0.3f, 20).Put(1, 20, 0.3f, 20).Hold(0, Buttons.Accel).Hold(1, Buttons.Accel);
        lab.Run(20);
        Assert.That((lab[0].Position - lab[1].Position).Length(), Is.GreaterThan(1.5f));
    }

    [Test]
    public void 頭突きは前の羊を横へ弾いて遅らせる()
    {
        var lab = new Lab().Put(0, 20, 0, 22).Put(1, 22.3f, 0.4f, 22);
        lab.Hold(0, Buttons.Accel | Buttons.Ram).Hold(1, Buttons.Accel);
        Assert.That(lab.Run(20, RaceEventKind.RamHit, 0), Is.EqualTo(1));
        Assert.That(lab[1].Side, Is.GreaterThan(1));
        Assert.That(lab[1].Speed, Is.LessThan(lab[0].Speed));
    }

    [Test]
    public void 元気が足りないと頭突きは出ない()
    {
        var lab = new Lab(1).Put(0, 20, 0, 20);
        lab[0].Stamina = 0;
        Assert.That(lab.Hold(0, Buttons.Ram).Run(1, RaceEventKind.Ram), Is.Zero);
    }

    [Test]
    public void 押しっぱなしでは頭突きは1回しか出ない()
    {
        var lab = new Lab(1).Put(0, 20, 0, 20).Hold(0, Buttons.Accel | Buttons.Ram);
        Assert.That(lab.Run(200, RaceEventKind.Ram), Is.EqualTo(1));
    }

    [Test]
    public void 干し草は_ぶつかると遅くなり_頭突きなら突き破れる()
    {
        float After(Buttons b)
        {
            var lab = new Lab(1);
            var bale = lab.Sim.Course.Bales[2];
            lab.Put(0, bale.S - 5, bale.Side, 22).Hold(0, Buttons.Accel | b);
            Assert.That(lab.Run(15, RaceEventKind.BaleBreak), Is.EqualTo(1));
            return lab[0].Speed;
        }
        Assert.That(After(Buttons.Ram), Is.GreaterThan(After(0) * 1.3f));
    }

    [Test]
    public void 真後ろに付き続けると引っ張られて加速する()
    {
        var lab = new Lab().Put(0, 20, 0, Lab.Balance.Rules.TopSpeed * 0.92f).Put(1, 27, 0, Lab.Balance.Rules.TopSpeed * 0.92f).Hold(0, Buttons.Accel).Hold(1, Buttons.Accel);
        Assert.That(lab.Run(100, RaceEventKind.Boost, 0), Is.GreaterThan(0));
    }
}

public sealed class ItemTests
{
    [Test]
    public void 箱を取ると_少したってアイテムが決まる()
    {
        var lab = new Lab(1);
        var box = lab.Sim.Course.Boxes[1];
        lab.Put(0, box.S - 4, box.Side, 20).Hold(0, Buttons.Accel);
        Assert.That(lab.Run(20, RaceEventKind.Box), Is.EqualTo(1));
        Assert.That(lab[0].Item, Is.EqualTo(ItemId.None));
        lab.Run(lab.Rules.RouletteFrames);
        Assert.That(lab[0].Item, Is.Not.EqualTo(ItemId.None));
    }

    [Test]
    public void 干し草で速くなる()
    {
        var lab = new Lab(1).Put(0, 20, 0, 22).Use(0, ItemId.Hay).Hold(0, Buttons.Accel);
        lab.Run(30);
        Assert.That(lab[0].Speed, Is.GreaterThan(lab.Rules.TopSpeed * 1.1f));
        Assert.That(lab[0].Item, Is.EqualTo(ItemId.None));
    }

    [Test]
    public void バリカンは前の羊の毛を刈る()
    {
        var lab = new Lab().Put(0, 20, -2, 20).Put(1, 45, 2, 20);
        lab.Run(1);
        lab.Use(0, ItemId.Clippers).Hold(0, Buttons.Accel).Hold(1, Buttons.Accel);
        Assert.That(lab.Run(180, RaceEventKind.Shear, 1), Is.EqualTo(1));
        Assert.That(lab[1].Shorn, Is.GreaterThan(0));
        Assert.That(lab[0].Shorn, Is.Zero);
    }

    [Test]
    public void 干し草ロールは後ろの羊を転ばせる()
    {
        var lab = new Lab().Put(0, 40, 0, 20).Put(1, 25, 0, 20).Use(0, ItemId.HayRoll).Hold(0, Buttons.Accel).Hold(1, Buttons.Accel);
        Assert.That(lab.Run(120, RaceEventKind.Spin, 1), Is.EqualTo(1));
    }

    [Test]
    public void カウベルは前の羊だけを驚かせる()
    {
        var lab = new Lab(3).Put(0, 40, 0, 10).Put(1, 60, 0, 10).Put(2, 20, 0, 10);
        lab.Use(0, ItemId.Bell);
        Assert.That((lab[0].Startle > 0, lab[1].Startle > 0, lab[2].Startle > 0), Is.EqualTo((false, true, false)));
    }

    [Test]
    public void 黄金の毛は何をされても平気で_触れた相手を転ばせる()
    {
        var lab = new Lab().Put(0, 40, 0, 20).Put(1, 40, 1.5f, 20).Use(0, ItemId.Golden);
        lab.Run(5);
        Assert.That(lab[1].Spin, Is.GreaterThan(0));
        lab.Put(1, 30, 0, 20).Use(1, ItemId.Bell);
        Assert.That(lab[0].Startle, Is.Zero);
    }

    [Test]
    public void 牧羊犬は間を飛ばして先頭だけを転ばせる()
    {
        var lab = new Lab(3).Put(0, 20, 0, 10).Put(1, 50, 0, 10).Put(2, 90, 0, 10);
        lab.Run(1);
        lab.Use(0, ItemId.Dog);
        var (middle, first) = (0, 0);
        for (var t = 0; t < 400; t++) { lab.Run(1); foreach (var e in lab.Sim.Events) if (e.Kind is RaceEventKind.Spin) { if (e.Racer == 1) middle++; if (e.Racer == 2) first++; } }
        Assert.That((middle, first), Is.EqualTo((0, 1)));
    }

    [Test]
    public void 後ろの順位ほど強いアイテムが出る()
    {
        int Strong(int racer)
        {
            var lab = new Lab(4, seed: 99);
            for (var i = 0; i < 4; i++) lab.Put(i, 200 - i * 12);
            var n = 0;
            for (var t = 0; t < 300; t++)
            {
                (lab[racer].Item, lab[racer].Roulette) = (ItemId.None, 1);
                lab.Run(1);
                if (lab[racer].Item is ItemId.Golden or ItemId.Dog) n++;
            }
            return n;
        }
        Assert.That(Strong(0), Is.Zero);
        Assert.That(Strong(3), Is.GreaterThan(100));
    }
}
