using System;
using System.Numerics;
using NUnit.Framework;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;

namespace SheepDerby.Tests;

[TestFixtureSource(typeof(CourseCatalog), nameof(CourseCatalog.All))]
public sealed class CourseTests(Course course)
{
    static float Shoulder => Lab.Balance.Rules.Shoulder;

    [Test]
    public void 長さは遊びやすい範囲に収まる() => Assert.That(course.Length, Is.InRange(550, 880), course.Name);

    [Test]
    public void 曲がりは柵の内側が重ならない緩さである()
    {
        for (var s = 0f; s < course.Length; s++)
            Assert.That(1 / MathF.Max(1e-4f, MathF.Abs(course.Bend(s))), Is.GreaterThan(course.Half(s) + Shoulder + 1), $"{course.Name} S={s:F0}");
    }

    [Test]
    public void 離れた区間どうしの柵は重ならない()
    {
        for (var a = 0f; a < course.Length; a += 3)
            for (var b = a + 45; b < course.Length; b += 3)
            {
                if (MathF.Abs(Course.Wrap(b - a, course.Length)) < 45) continue;
                var gap = Vector2.Distance(new(course.Center(a).X, course.Center(a).Z), new(course.Center(b).X, course.Center(b).Z));
                Assert.That(gap, Is.GreaterThan(course.Half(a) + course.Half(b) + Shoulder * 2 + 1), $"{course.Name} {a:F0} と {b:F0}");
            }
    }

    [Test]
    public void 位置から道のりと横ずれに戻せる()
    {
        for (var s = 0f; s < course.Length; s += 7)
            foreach (var side in new[] { -5f, 0, 5 })
            {
                var spot = course.Project(course.At(s, side), s);
                Assert.That(MathF.Abs(Course.Wrap(spot.S - s, course.Length)), Is.LessThan(0.8f));
                Assert.That(spot.Side, Is.EqualTo(side).Within(0.3f));
            }
    }

    [Test]
    public void 置いた物はすべて道の上にある()
    {
        void Check(float s, float side, string what)
        {
            Assert.That(s, Is.InRange(0, course.Length), $"{course.Name} {what}");
            Assert.That(MathF.Abs(side), Is.LessThan(course.Half(s)), $"{course.Name} {what} S={s}");
        }
        foreach (var x in course.Boxes) Check(x.S, x.Side, "箱");
        foreach (var x in course.Bales) Check(x.S, x.Side, "干し草");
        foreach (var x in course.Ramps) Check(x.Area.S, x.Area.Side, "ジャンプ台");
        foreach (var x in course.Clovers) Check(x.S, x.Side, "クローバー");
        foreach (var x in course.Muds) Check(x.S, x.Side, "ぬかるみ");
    }
}
