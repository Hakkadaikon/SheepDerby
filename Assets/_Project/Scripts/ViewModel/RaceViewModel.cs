using System;
using System.Numerics;
using ObservableCollections;
using R3;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;

namespace SheepDerby.ViewModel;

/// <summary>順位表の1行。</summary>
public readonly record struct Standing(int Racer, int Rider, bool Local, bool Finished);

/// <summary>レース中の画面に出す値。</summary>
public sealed class RaceViewModel : IDisposable
{
    const int BannerTicks = 100;

    int bannerLeft, noteLeft;

    public RaceSession Session { get; private set; }

    public ReactiveProperty<int> Rank { get; } = new(1);
    public ReactiveProperty<int> Racers { get; } = new(1);
    public ReactiveProperty<string> Lap { get; } = new("");
    /// <summary>今の周をどこまで走ったか。0〜1。</summary>
    public ReactiveProperty<float> LapProgress { get; } = new();
    /// <summary>すぐ前との距離 (m)。先頭なら後ろとの距離、1人なら 0。</summary>
    public ReactiveProperty<float> Gap { get; } = new();
    /// <summary>合図からの時間（フレーム）。</summary>
    public ReactiveProperty<int> Time { get; } = new();
    public ReactiveProperty<int> Kmh { get; } = new();
    /// <summary>元気。0〜1。</summary>
    public ReactiveProperty<float> Stamina { get; } = new(1);
    /// <summary>頭突きを出せるか。</summary>
    public ReactiveProperty<bool> CanRam { get; } = new();
    public ReactiveProperty<int> DriftLevel { get; } = new();
    public ReactiveProperty<ItemId> Item { get; } = new();
    public ReactiveProperty<int> Uses { get; } = new();
    /// <summary>アイテムを選んでいる最中か。</summary>
    public ReactiveProperty<bool> Rolling { get; } = new();
    public ReactiveProperty<bool> WrongWay { get; } = new();
    /// <summary>真ん中に大きく出す文字。空なら出さない。</summary>
    public ReactiveProperty<string> Banner { get; } = new("");
    /// <summary>その下に小さく出す知らせ。</summary>
    public ReactiveProperty<string> Note { get; } = new("");
    /// <summary>牧羊犬が後ろに迫っている。</summary>
    public ReactiveProperty<bool> DogAlert { get; } = new();
    /// <summary>順位の順。</summary>
    public ObservableList<Standing> Standings { get; } = [];

    int wrongTicks, dogTicks;

    public void Bind(RaceSession session)
    {
        Session = session;
        (bannerLeft, noteLeft, wrongTicks, dogTicks) = (0, 0, 0, 0);
        (Banner.Value, Note.Value, WrongWay.Value, DogAlert.Value) = ("", "", false, false);
        Racers.Value = session.State.Racers.Length;
        Standings.Clear();
        for (var i = 0; i < session.State.Racers.Length; i++) Standings.Add(new(-1, -1, false, false)); // 誰でもない行。最初の順位が必ず「変わった行」になる
        Refresh();
    }

    ref Racer Me => ref Session.State.Racers[Session.LocalPlayer];

    /// <summary>計算が1フレーム進むたびに呼ぶ。</summary>
    public void Refresh()
    {
        ref readonly var r = ref Me;
        var (state, rules) = (Session.State, Session.Simulation.Balance.Rules);
        Rank.Value = r.Rank;
        Lap.Value = $"{Math.Clamp(r.Lap, 1, Session.Config.Laps)}/{Session.Config.Laps}";
        LapProgress.Value = r.Lap < 1 ? 0 : MathF.Round(r.S / Session.Simulation.Course.Length, 2);
        Time.Value = r.Finished ? r.FinishTick : state.RaceTick;
        Kmh.Value = (int)(MathF.Abs(r.Speed) * 3.6f);
        Stamina.Value = r.Stamina / rules.StaminaMax;
        CanRam.Value = r.Stamina >= rules.RamCost && r.RamWait == 0;
        DriftLevel.Value = r.Drifting ? r.DriftLevel : 0;
        Item.Value = r.Item;
        Uses.Value = r.Uses;
        Rolling.Value = r.Roulette > 0;

        var forward = new Vector3(MathF.Sin(r.Yaw), 0, MathF.Cos(r.Yaw));
        wrongTicks = r.Speed > 3 && !r.Finished && Vector3.Dot(forward, Session.Simulation.Course.Forward(r.S)) < -0.3f ? wrongTicks + 1 : 0;
        WrongWay.Value = wrongTicks > 40;
        if (dogTicks > 0 && --dogTicks == 0) DogAlert.Value = false;
        if (bannerLeft > 0 && --bannerLeft == 0) Banner.Value = "";
        if (noteLeft > 0 && --noteLeft == 0) Note.Value = "";

        for (var i = 0; i < state.Racers.Length; i++)
        {
            ref readonly var x = ref state.Racers[i];
            var row = new Standing(i, x.Rider, i == Session.LocalPlayer, x.Finished);
            if (Standings[x.Rank - 1] != row) Standings[x.Rank - 1] = row; // 変わった行だけを描き直す
        }
        Gap.Value = Standings.Count < 2 ? 0 : MathF.Round(MathF.Abs(
            Session.Simulation.Progress(state.Racers[Standings[r.Rank == 1 ? 1 : r.Rank - 2].Racer]) - Session.Simulation.Progress(r)), 1);
        foreach (var e in Session.Events) On(e);
    }

    void On(in RaceEvent e)
    {
        var mine = e.Racer == Session.LocalPlayer;
        switch (e.Kind)
        {
            case RaceEventKind.Count: Show(e.Value.ToString(), 59); break;
            case RaceEventKind.Go: Show("スタート！", 70); break;
            case RaceEventKind.StartDash when mine: Tell("ロケットスタート！"); break;
            case RaceEventKind.StartFail when mine: Tell("あわてすぎ！"); break;
            case RaceEventKind.Lap when mine: Show(e.Value == Session.Config.Laps ? "最後の1周！" : $"{e.Value}周目", BannerTicks); break;
            case RaceEventKind.Finish when mine: Show("ゴール！", 400); break;
            case RaceEventKind.Shear when mine: Tell("毛を刈られた！"); break;
            case RaceEventKind.Shear when e.Other == Session.LocalPlayer: Tell($"{Name(e.Racer)}の羊を丸刈りにした！"); break;
            case RaceEventKind.Spin when e.Other == Session.LocalPlayer && !mine: Tell($"{Name(e.Racer)}を転ばせた！"); break;
            case RaceEventKind.RamHit when mine: Tell($"{Name(e.Other)}に頭突き！"); break;
            case RaceEventKind.RamHit when e.Other == Session.LocalPlayer: Tell($"{Name(e.Racer)}に頭突きされた！"); break;
            case RaceEventKind.Startle when mine: Tell("カウベルに驚いた！"); break;
            case RaceEventKind.Regrow when mine: Tell("毛が生えそろった！"); break;
            case RaceEventKind.DogNear when mine: (DogAlert.Value, dogTicks) = (true, 90); break;
        }
    }

    public string Name(int racer) => Roster.All[Session.State.Racers[racer].Rider].Rider.Name;
    void Show(string text, int ticks) => (Banner.Value, bannerLeft) = (text, ticks);
    void Tell(string text) => (Note.Value, noteLeft) = (text, BannerTicks);

    public void Dispose() => Disposable.Combine(Rank, Lap, Time, Banner, Note).Dispose();
}
