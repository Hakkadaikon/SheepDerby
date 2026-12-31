using System;
using R3;
using SheepDerby.Model.Race;

namespace SheepDerby.ViewModel;

/// <summary>声を出すきっかけ。Who は乗り手の番号、実況なら -1。Force は、いま話している声を止めてでも出す。</summary>
public readonly record struct Cue(int Who, string Scene, bool Force = false, int Racer = -1);

/// <summary>場面から、誰が何を話すかを決める。</summary>
public sealed class CueViewModel : IDisposable
{
    readonly AppFlowViewModel flow;
    readonly RaceViewModel race;
    readonly ResultViewModel result;
    readonly CompositeDisposable disposables = new();
    int lastTold, leadTold;

    public CueViewModel(AppFlowViewModel flow, RaceViewModel race, ResultViewModel result)
    {
        (this.flow, this.race, this.result) = (flow, race, result);
    }

    /// <summary>聞き手がそろってから呼ぶ。先に始めると、タイトルの声を聞き逃す。</summary>
    public void Begin()
    {
        flow.Screen.Subscribe(this, static (x, self) => self.On(x)).AddTo(disposables);
        flow.Panel.Where(static x => x is AppPanel.Settings).Subscribe(this, static (_, self) => self.Announce("settings")).AddTo(disposables);
    }

    public Subject<Cue> Spoken { get; } = new();
    void Announce(string scene, bool force = true) => Spoken.OnNext(new(-1, scene, force));

    void On(AppScreen screen)
    {
        switch (screen)
        {
            case AppScreen.Title: Announce("title"); break;
            case AppScreen.Rider: Announce("select"); break;
            case AppScreen.Result: Spoken.OnNext(new(result.Winner, "win", true)); if (result.NewRecord) Announce("record"); break;
            case AppScreen.Cup: Announce("cup"); break;
            case AppScreen.Race when flow.Session.Value is { State.Tick: 0 }: (lastTold, leadTold) = (0, 0); break;
        }
    }

    /// <summary>乗り手を選んだ。</summary>
    public void Pick(int rider) => Spoken.OnNext(new(rider, "select", true));
    public void PickCourse(int course) => Announce("course" + course);

    /// <summary>計算の中で起きたことを受け取る。</summary>
    public void On(in RaceEvent e)
    {
        if (race.Session is not { } session) return;
        var (state, me) = (session.State, session.LocalPlayer);
        var (mine, racer) = (e.Racer == me, e.Racer);
        void Say(string scene, bool force = false) => Spoken.OnNext(new(state.Racers[racer].Rider, scene, force, racer));
        switch (e.Kind)
        {
            case RaceEventKind.Count when e.Value == 3: Announce("ready"); break;
            case RaceEventKind.Go:
                Announce("go");
                for (racer = 0; racer < state.Racers.Length; racer++) if (racer == me) Say("start");
                break;
            case RaceEventKind.StartDash when mine: Announce("dash", false); break;
            case RaceEventKind.StartFail when mine: Announce("fail", false); break;
            case RaceEventKind.Boost when (BoostKind)e.Value is BoostKind.Hay or BoostKind.Drift3 or BoostKind.Slip: Say("boost"); break;
            case RaceEventKind.Jump: Say("jump"); break;
            case RaceEventKind.Ram: Say("ram", mine); break;
            case RaceEventKind.RamHit: Say("hit"); racer = e.Other; Say("hurt", true); break;
            case RaceEventKind.Spin: Say("hurt", true); if (mine) Announce("spin", false); break;
            case RaceEventKind.MoverHit: Say("hurt", true); break;
            case RaceEventKind.Shear: Say("shear", true); if (mine || e.Other == me) Announce("shear", false); break;
            case RaceEventKind.Startle: Say("startle", true); break;
            case RaceEventKind.ItemUse when (Model.Balance.ItemId)e.Value is Model.Balance.ItemId.Golden: Say("golden", true); if (mine) Announce("golden", false); break;
            case RaceEventKind.ItemUse when (Model.Balance.ItemId)e.Value is Model.Balance.ItemId.Dog: Announce("dog"); break;
            case RaceEventKind.Overtake when mine && e.Value == 1 && state.RaceTick > leadTold: leadTold = state.RaceTick + 900; Announce("lead"); break;
            case RaceEventKind.Overtake: Say("overtake"); break;
            case RaceEventKind.Lap when mine: Announce(e.Value == session.Config.Laps ? "final" : "lap"); break;
            case RaceEventKind.Finish when mine: Announce(session.Config.TimeAttack ? "finish3" : e.Value switch { 1 => "finish1", 2 => "finish2", _ => "finish3" }); Say(e.Value <= 1 ? "win" : e.Value > 3 ? "lose" : "overtake"); break;
        }
        ref readonly var r = ref state.Racers[me];
        if (state.Racers.Length > 2 && r.Rank == state.Racers.Length && !r.Finished && state.RaceTick > 1500 && lastTold == 0) { lastTold = 1; Announce("last", false); }
    }

    public void Dispose() => disposables.Dispose();
}
