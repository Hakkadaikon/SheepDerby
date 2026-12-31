using System;
using System.Collections.Generic;
using R3;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Cpu;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;

namespace SheepDerby.ViewModel;

public enum AppScreen : byte { Title, Rider, Course, Race, Pause, Result, Cup }
/// <summary>画面の上に重ねて開く物。</summary>
public enum AppPanel : byte { None, Settings, HowTo }
public enum GameMode : byte { Single, GrandPrix, TimeAttack }

/// <summary>調整表の出どころ。</summary>
public interface IBalanceSource { BalanceSet Balance { get; } }

/// <summary>タイトル→乗り手→コース→レース→結果の流れ。</summary>
public sealed class AppFlowViewModel : IDisposable
{
    /// <summary>自分がゴールしてから結果に移るまで（フレーム）。</summary>
    const int FinishTicks = 260;

    readonly SettingsViewModel settings;
    readonly IBalanceSource balance;
    readonly IInputSource local;
    readonly RaceViewModel race;
    readonly ResultViewModel result;
    readonly RecordViewModel records;
    readonly CompositeDisposable disposables = new();
    int finished;

    public AppFlowViewModel(SettingsViewModel settings, IBalanceSource balance, IInputSource local, RaceViewModel race, ResultViewModel result, RecordViewModel records)
    {
        (this.settings, this.balance, this.local, this.race, this.result, this.records) = (settings, balance, local, race, result, records);
        void On(ReactiveCommand<Unit> command, Action<AppFlowViewModel> action) => command.Subscribe((this, action), static (_, x) => x.action(x.Item1)).AddTo(disposables);
        PlayCommand.Subscribe(this, static (mode, self) => { self.Mode.Value = mode; self.Screen.Value = AppScreen.Rider; }).AddTo(disposables);
        PickRiderCommand.Subscribe(this, static (rider, self) =>
        {
            self.settings.Rider.Set(rider);
            if (self.Mode.Value is GameMode.GrandPrix) self.StartCup(); else self.Screen.Value = AppScreen.Course;
        }).AddTo(disposables);
        PickCourseCommand.Subscribe(this, static (course, self) => { self.settings.Course.Set(course); self.Start((CourseId)course); }).AddTo(disposables);
        On(NextCommand, static x => x.Next());
        On(RetryCommand, static x => x.Start(x.race.Session.Config.Course));
        On(PauseCommand, static x => { if (x.Screen.Value is AppScreen.Race) x.Screen.Value = AppScreen.Pause; });
        On(ResumeCommand, static x => { if (x.Screen.Value is AppScreen.Pause) x.Screen.Value = AppScreen.Race; });
        On(BackToTitleCommand, static x => { x.Panel.Value = AppPanel.None; x.Screen.Value = AppScreen.Title; });
        On(BackCommand, static x => x.Back());
        OpenCommand.Subscribe(this, static (panel, self) => self.Panel.Value = panel).AddTo(disposables);
    }

    public ReactiveProperty<AppScreen> Screen { get; } = new(AppScreen.Title);
    public ReactiveProperty<AppPanel> Panel { get; } = new(AppPanel.None);
    public ReactiveProperty<GameMode> Mode { get; } = new(GameMode.Single);
    public ReactiveProperty<RaceSession> Session { get; } = new(null);
    /// <summary>タイムアタックで一緒に走る、過去の自分。無ければ null。</summary>
    public RaceSession Ghost { get; private set; }
    /// <summary>グランプリの何戦目か（0 から）。</summary>
    public int Round { get; private set; }

    public ReactiveCommand<GameMode> PlayCommand { get; } = new();
    public ReactiveCommand<int> PickRiderCommand { get; } = new();
    public ReactiveCommand<int> PickCourseCommand { get; } = new();
    /// <summary>結果から先へ進む。</summary>
    public ReactiveCommand<Unit> NextCommand { get; } = new();
    public ReactiveCommand<Unit> RetryCommand { get; } = new();
    public ReactiveCommand<Unit> PauseCommand { get; } = new();
    public ReactiveCommand<Unit> ResumeCommand { get; } = new();
    public ReactiveCommand<Unit> BackToTitleCommand { get; } = new();
    public ReactiveCommand<Unit> BackCommand { get; } = new();
    public ReactiveCommand<AppPanel> OpenCommand { get; } = new();
    /// <summary>終了する。実際に閉じるのは View。</summary>
    public ReactiveCommand<Unit> QuitCommand { get; } = new();

    public bool IsRunning => Screen.Value is AppScreen.Race;
    /// <summary>グランプリの途中か。途中でのやり直しはできない。</summary>
    public bool InCup => Mode.Value is GameMode.GrandPrix;

    void StartCup()
    {
        Round = 0;
        result.ResetCup();
        Start(CourseId.SiloFarm);
    }

    void Start(CourseId course)
    {
        if (InCup && Screen.Value is AppScreen.Pause) return;
        var seed = (uint)Environment.TickCount | 1;
        var session = Create(course, seed);
        finished = 0;
        Panel.Value = AppPanel.None;
        records.Begin();
        race.Bind(session);
        Ghost = Mode.Value is GameMode.TimeAttack && records.Best((int)course) is { } best && best.BalanceHash == balance.Balance.Hash
            ? new(balance.Balance, session.Config with { Riders = [best.Rider], Laps = TimeAttackLaps, Seed = 1 }, [new ReplayInputSource(best.Inputs)], 0) : null;
        Session.Value = session;
        Screen.Value = AppScreen.Race;
    }

    /// <summary>記録を比べられるよう、周回数は設定によらず同じにする。</summary>
    public const int TimeAttackLaps = 3;

    RaceSession Create(CourseId course, uint seed)
    {
        var (table, me) = (balance.Balance, settings.Rider.Value);
        if (Mode.Value is GameMode.TimeAttack) return new(table, new(course, [me], TimeAttackLaps, 1, true), [local], 0);
        // 自分は最後尾から始め、残りの顔ぶれと並びはレースごとに変える。グランプリでは全員がそろう
        var count = InCup ? Roster.All.Length : settings.Racers.Value;
        List<int> others = [];
        for (var i = 0; i < Roster.All.Length; i++) if (i != me) others.Add(i);
        var random = new Random((int)(seed & 0x7FFFFFFF));
        for (var i = others.Count - 1; i > 0; i--) { var k = random.Next(i + 1); (others[i], others[k]) = (others[k], others[i]); }
        int[] riders = [.. others.GetRange(0, count - 1), me];
        var sources = new IInputSource[count];
        for (var i = 0; i < count - 1; i++) sources[i] = new CpuInputSource(i, count - 1, table.Cpu(settings.CpuLevel.Value), seed + (uint)i);
        sources[^1] = local;
        return new(table, new(course, riders, settings.Laps.Value, seed, Player: count - 1), sources, count - 1);
    }

    void Next()
    {
        if (Screen.Value is AppScreen.Cup || !InCup) { Screen.Value = InCup ? AppScreen.Title : AppScreen.Course; return; }
        if (Round + 1 < CourseCatalog.All.Length) { Round++; Start((CourseId)Round); return; }
        result.ShowCup();
        Screen.Value = AppScreen.Cup;
    }

    void Back()
    {
        if (Panel.Value is not AppPanel.None) { Panel.Value = AppPanel.None; return; }
        Screen.Value = Screen.Value switch
        {
            AppScreen.Rider => AppScreen.Title,
            AppScreen.Course => AppScreen.Rider,
            AppScreen.Pause => AppScreen.Race,
            AppScreen.Result when !InCup => AppScreen.Course,
            AppScreen.Cup => AppScreen.Title,
            var x => x,
        };
    }

    /// <summary>計算が1フレーム進むたびに呼ぶ。</summary>
    public void AfterTick()
    {
        var session = Session.Value;
        if (Mode.Value is GameMode.TimeAttack) records.Add(session.LastInputs[0]);
        race.Refresh();
        Ghost?.TryStep();
        if (!session.State.Racers[session.LocalPlayer].Finished && session.State.Phase is not RacePhase.Finished || ++finished < FinishTicks) return;
        // 自分がゴールしたら、残りは画面に出さずに最後まで計算する
        for (var i = 0; i < 60 * 60 && session.State.Phase is not RacePhase.Finished; i++) session.TryStep();
        var best = records.Best((int)session.Config.Course);
        var record = Mode.Value is GameMode.TimeAttack && records.Submit(session);
        result.Show(session, InCup ? Round : -1, record, best);
        Screen.Value = AppScreen.Result;
    }

    public void Dispose() => disposables.Dispose();
}
