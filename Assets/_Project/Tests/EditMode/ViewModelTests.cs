using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ObservableCollections;
using R3;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Cpu;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;
using SheepDerby.Model.Settings;
using SheepDerby.ViewModel;

namespace SheepDerby.Tests;

public sealed class ViewModelTests
{
    sealed class Memory : ISettingsStore
    {
        public AppSettings Settings = new() { Laps = 1 };
        public Records Records = new();
        public AppSettings Load() => Settings;
        public void Save(AppSettings settings) => Settings = settings;
        public Records LoadRecords() => Records;
        public void SaveRecords(Records records) => Records = records;
    }

    sealed class Table : IBalanceSource { public BalanceSet Balance => Lab.Balance; }

    /// <summary>手元の人の代わりに CPU の頭で走る。</summary>
    sealed class Auto : IInputSource
    {
        readonly Dictionary<Simulation, CpuInputSource> brains = [];
        public bool TryGet(int tick, Simulation sim, out PlayerInput input)
        {
            if (!brains.TryGetValue(sim, out var brain)) brains[sim] = brain = new(sim.State.Racers.Length - 1, -1, Lab.Balance.Cpu(4), 3);
            return brain.TryGet(tick, sim, out input);
        }
    }

    sealed class App
    {
        public readonly Memory Store = new();
        public readonly SettingsViewModel Settings;
        public readonly RaceViewModel Race = new();
        public readonly ResultViewModel Result = new();
        public readonly RecordViewModel Records;
        public readonly AppFlowViewModel Flow;
        public readonly CueViewModel Cues;
        public readonly List<Cue> Spoken = [];

        public App(AppSettings saved = null)
        {
            if (saved is not null) Store.Settings = saved;
            Settings = new(Store);
            Records = new(Store);
            Flow = new(Settings, new Table(), new Auto(), Race, Result, Records);
            Cues = new(Flow, Race, Result);
            Cues.Spoken.Subscribe(Spoken.Add);
            Cues.Begin();
        }

        public App RunRace()
        {
            for (var t = 0; t < 60 * 300 && Flow.IsRunning; t++)
            {
                Flow.Session.Value.TryStep();
                foreach (var e in Flow.Session.Value.Events) Cues.On(e);
                Flow.AfterTick();
            }
            return this;
        }
    }

    [Test]
    public void 始まるときに_全部の行へ名前が届く()
    {
        var race = new RaceViewModel();
        HashSet<int> written = [];
        race.Standings.ObserveReplace().Subscribe(x => written.Add(x.Index));
        // 番号 0 の乗り手が、相手として1位に並ぶ
        race.Bind(new RaceSession(Lab.Balance, new(CourseId.SiloFarm, [0, 1], 1, 1), [new Auto(), new Auto()], 1));
        Assert.That(written, Is.EquivalentTo(Enumerable.Range(0, race.Standings.Count)));
    }

    [Test]
    public void 一人で遊ぶ流れは_乗り手_コース_レース_結果の順()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.Single);
        Assert.That(app.Flow.Screen.Value, Is.EqualTo(AppScreen.Rider));
        app.Flow.PickRiderCommand.Execute(2);
        Assert.That(app.Flow.Screen.Value, Is.EqualTo(AppScreen.Course));
        app.Flow.PickCourseCommand.Execute(1);
        Assert.That(app.Flow.Session.Value.Config.Course, Is.EqualTo(CourseId.GrainRoad));
        Assert.That(app.Flow.Session.Value.State.Racers[app.Flow.Session.Value.LocalPlayer].Rider, Is.EqualTo(2));
        app.RunRace();
        Assert.That(app.Flow.Screen.Value, Is.EqualTo(AppScreen.Result));
        Assert.That(app.Result.Rows.Count, Is.EqualTo(4));
        Assert.That(app.Result.Rows.Count(static x => x.Local), Is.EqualTo(1));
        Assert.That(app.Spoken.Select(static x => x.Scene), Is.SupersetOf(new[] { "title", "select", "ready", "go", "start", "win" }));
    }

    const string Page = "https://hakkadaikon.github.io/SheepDerby/";

    [Test]
    public void 共有する文に_コースと順位と時間とハッシュタグが入る()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.Single);
        app.Flow.PickRiderCommand.Execute(0);
        app.Flow.PickCourseCommand.Execute(1);
        app.RunRace();
        var me = app.Result.Rows.Single(static x => x.Local);
        Assert.That(app.Result.ShareText, Is.EqualTo($"穀物うねり街道で4頭中{me.Place}位！\n{me.Name}＆{me.Sheep}　{me.Time}\n\n{Page}\n#おっさん羊ダービー"));
    }

    [Test]
    public void タイムアタックの共有する文は_順位ではなく時間を伝える()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.TimeAttack);
        app.Flow.PickRiderCommand.Execute(0);
        app.Flow.PickCourseCommand.Execute(0);
        app.RunRace();
        var me = app.Result.Rows.Single();
        Assert.That(app.Result.ShareText, Is.EqualTo($"サイロ牧場のタイムアタックを {me.Time} で完走。新記録！\n{me.Name}＆{me.Sheep}\n\n{Page}\n#おっさん羊ダービー"));
    }

    [Test]
    public void グランプリの共有する文は_総合順位と点を伝える()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.GrandPrix);
        app.Flow.PickRiderCommand.Execute(0);
        for (var round = 0; round < 3; round++) { app.RunRace(); app.Flow.NextCommand.Execute(Unit.Default); }
        var me = app.Result.Rows.Single(static x => x.Local);
        Assert.That(app.Result.ShareText, Is.EqualTo($"グランプリで総合{me.Place}位（{me.Points}点）！\n{me.Name}＆{me.Sheep}\n\n{Page}\n#おっさん羊ダービー"));
    }

    [Test]
    public void グランプリは3戦の合計点で順位が決まる()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.GrandPrix);
        app.Flow.PickRiderCommand.Execute(0);
        for (var round = 0; round < 3; round++)
        {
            Assert.That((int)app.Flow.Session.Value.Config.Course, Is.EqualTo(round));
            app.RunRace();
            app.Flow.NextCommand.Execute(Unit.Default);
        }
        Assert.That(app.Flow.Screen.Value, Is.EqualTo(AppScreen.Cup));
        Assert.That(app.Result.Rows.Sum(static x => x.Points), Is.EqualTo(45 * 3));
        Assert.That(app.Result.Rows.Select(static x => x.Points), Is.Ordered.Descending);
        app.Flow.NextCommand.Execute(Unit.Default);
        Assert.That(app.Flow.Screen.Value, Is.EqualTo(AppScreen.Title));
    }

    [Test]
    public void タイムアタックの記録は_同じ走りとして再生できる()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.TimeAttack);
        app.Flow.PickRiderCommand.Execute(3);
        app.Flow.PickCourseCommand.Execute(0);
        Assert.That(app.Flow.Ghost, Is.Null);
        app.RunRace();
        Assert.That(app.Result.NewRecord, Is.True);
        var total = app.Store.Records.Items.Single().Total;
        app.Flow.RetryCommand.Execute(Unit.Default);
        var ghost = app.Flow.Ghost;
        Assert.That(ghost, Is.Not.Null);
        while (ghost.State.Phase is not RacePhase.Finished) ghost.TryStep();
        Assert.That(ghost.State.Racers[0].FinishTick, Is.EqualTo(total));
    }

    [Test]
    public void 遅い走りでは記録は変わらない()
    {
        var app = new App();
        app.Store.Records.Items = [new() { Course = 0, Total = 1, BalanceHash = Lab.Balance.Hash }];
        app.Flow.PlayCommand.Execute(GameMode.TimeAttack);
        app.Flow.PickRiderCommand.Execute(3);
        app.Flow.PickCourseCommand.Execute(0);
        app.RunRace();
        Assert.That(app.Result.NewRecord, Is.False);
        Assert.That(app.Store.Records.Items.Single().Total, Is.EqualTo(1));
    }

    [Test]
    public void 一時停止中は戻るで再開する()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.Single);
        app.Flow.PickRiderCommand.Execute(0);
        app.Flow.PickCourseCommand.Execute(0);
        app.Flow.PauseCommand.Execute(Unit.Default);
        Assert.That(app.Flow.IsRunning, Is.False);
        app.Flow.BackCommand.Execute(Unit.Default);
        Assert.That(app.Flow.IsRunning, Is.True);
    }

    [Test]
    public void 人数の多かった版の設定が残っていても_4人で走れる()
    {
        var app = new App(new() { Laps = 1, Racers = 8, Rider = 7 });
        Assert.That((app.Settings.Racers.Value, app.Settings.Rider.Value), Is.EqualTo((4, 3)));
        app.Flow.PlayCommand.Execute(GameMode.Single);
        app.Flow.PickRiderCommand.Execute(app.Settings.Rider.Value);
        app.Flow.PickCourseCommand.Execute(0);
        Assert.That(app.Flow.Session.Value.State.Racers.Length, Is.EqualTo(4));
    }

    [Test]
    public void 順位表は全員を1度ずつ並べる()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.Single);
        app.Flow.PickRiderCommand.Execute(0);
        app.Flow.PickCourseCommand.Execute(2);
        for (var t = 0; t < 1200; t++) { app.Flow.Session.Value.TryStep(); app.Flow.AfterTick(); }
        Assert.That(app.Race.Standings.Select(static x => x.Racer).OrderBy(static x => x), Is.EqualTo(Enumerable.Range(0, 4)));
        Assert.That(app.Race.Standings[app.Race.Rank.Value - 1].Local, Is.True);
    }

    [Test]
    public void 周の進みと前との差は_走った距離から出す()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.Single);
        app.Flow.PickRiderCommand.Execute(0);
        app.Flow.PickCourseCommand.Execute(0);
        var session = app.Flow.Session.Value;
        for (var t = 0; t < 1200; t++) { session.TryStep(); app.Flow.AfterTick(); }
        var (sim, racers) = (session.Simulation, session.State.Racers);
        ref var me = ref racers[session.LocalPlayer];
        Assert.That(app.Race.LapProgress.Value, Is.EqualTo(me.S / sim.Course.Length).Within(0.011f));
        // 先頭なら後ろとの差、それ以外はすぐ前との差
        var other = racers[app.Race.Standings[me.Rank == 1 ? 1 : me.Rank - 2].Racer];
        Assert.That(app.Race.Gap.Value, Is.EqualTo(System.Math.Abs(sim.Progress(other) - sim.Progress(me))).Within(0.11f));
    }

    [Test]
    public void 一人で走るときは_差が無い()
    {
        var app = new App();
        app.Flow.PlayCommand.Execute(GameMode.TimeAttack);
        app.Flow.PickRiderCommand.Execute(0);
        app.Flow.PickCourseCommand.Execute(0);
        for (var t = 0; t < 600; t++) { app.Flow.Session.Value.TryStep(); app.Flow.AfterTick(); }
        Assert.That(app.Race.Gap.Value, Is.Zero);
    }

    [Test]
    public void 設定を初期に戻しても_選んだ乗り手とコースは残る()
    {
        var app = new App();
        app.Settings.CpuLevel.Set(5);
        app.Settings.SfxVolume.Set(0.1f);
        app.Settings.Rider.Set(3);
        app.Settings.Course.Set(2);
        app.Settings.Reset();
        var fresh = new AppSettings();
        Assert.That((app.Settings.CpuLevel.Value, app.Settings.Laps.Value, app.Settings.SfxVolume.Value), Is.EqualTo((fresh.CpuLevel, fresh.Laps, fresh.SfxVolume)));
        Assert.That((app.Settings.Rider.Value, app.Settings.Course.Value), Is.EqualTo((3, 2)));
    }

    [TestCase(0, "-:--.--"), TestCase(60, "0:01.00"), TestCase(5430, "1:30.50")]
    public void 時間の書き方(int ticks, string text) => Assert.That(Format.Time(ticks), Is.EqualTo(text));

    [Test]
    public void 台本には_すべての場面の声がある()
    {
        var file = System.IO.Path.Combine(Here(), "../../../../Tools/Voice/lines.csv");
        var have = System.IO.File.ReadLines(file).Skip(1).Select(static x => x.Split(',')).Select(static x => x[0] + "-" + x[1]).ToHashSet();
        foreach (var scene in new[] { "select", "start", "boost", "ram", "hit", "hurt", "shear", "startle", "overtake", "golden", "jump", "win", "lose" })
            for (var i = 0; i < 4; i++) Assert.That(have, Does.Contain($"c{i}-{scene}"));

        static string Here([System.Runtime.CompilerServices.CallerFilePath] string path = "") => System.IO.Path.GetDirectoryName(path);
    }
}
