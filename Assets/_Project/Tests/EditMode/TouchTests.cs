using NUnit.Framework;
using SheepDerby.Model.Race;

namespace SheepDerby.Tests;

/// <summary>画面に触れる操作を、ほかの操作と同じ2バイトに直す決まり。</summary>
public sealed class TouchTests
{
    [Test]
    public void レース中は_触れていなくても走り続ける() =>
        Assert.That(PlayerInput.FromTouch(0, Buttons.None, RacePhase.Racing), Is.EqualTo(new PlayerInput(0, Buttons.Accel)));

    [Test]
    public void 止まるを押している間は_走らない() =>
        Assert.That(PlayerInput.FromTouch(0.5f, Buttons.Brake, RacePhase.Racing), Is.EqualTo(new PlayerInput(50, Buttons.Brake)));

    [Test]
    public void レース中のボタンは_走りながらそのまま効く() =>
        Assert.That(PlayerInput.FromTouch(-1, Buttons.Drift | Buttons.Item, RacePhase.Racing), Is.EqualTo(new PlayerInput(-100, Buttons.Accel | Buttons.Drift | Buttons.Item)));

    [Test]
    public void 合図の前は_ひとりでに走り出さない() => // 早く走り始めると出遅れるため
        Assert.That(PlayerInput.FromTouch(0, Buttons.None, RacePhase.Countdown).Has(Buttons.Accel), Is.False);

    [Test]
    public void 合図の前は_大きいボタンが走るになる() =>
        Assert.That(PlayerInput.FromTouch(0, Buttons.Drift, RacePhase.Countdown), Is.EqualTo(new PlayerInput(0, Buttons.Accel)));

    [TestCase(0f, 0f)]
    [TestCase(0.05f, 0f)]
    [TestCase(-0.05f, 0f)]
    [TestCase(1f, 1f)]
    [TestCase(-3f, -1f)]
    public void 指のずれは_遊びを除いてハンドルになる(float slide, float expected) =>
        Assert.That(PlayerInput.Slide(slide), Is.EqualTo(expected).Within(0.001f));

    [Test]
    public void 指を大きくずらすほど_大きく曲がる() =>
        Assert.That(PlayerInput.Slide(0.3f), Is.GreaterThan(0).And.LessThan(PlayerInput.Slide(0.6f)));
}
