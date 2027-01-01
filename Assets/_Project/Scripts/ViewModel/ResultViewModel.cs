using System;
using System.Collections.Generic;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Session;

namespace SheepDerby.ViewModel;

/// <summary>結果の1行。</summary>
/// <param name="Points">グランプリの合計点。1レースだけなら -1</param>
public sealed record ResultRow(int Place, int Rider, string Name, string Sheep, string Time, int Gain, int Points, bool Local);

/// <summary>レースの結果。</summary>
public sealed class ResultViewModel
{
    /// <summary>1位から順にもらえる点。</summary>
    static readonly int[] Score = [15, 12, 10, 8];

    readonly int[] points = new int[Roster.All.Length];

    public IReadOnlyList<ResultRow> Rows { get; private set; } = [];
    public string Title { get; private set; } = "";
    public string Note { get; private set; } = "";
    public int Place { get; private set; }
    /// <summary>1着の乗り手。</summary>
    public int Winner { get; private set; }
    public bool NewRecord { get; private set; }
    /// <summary>SNS に投稿する文の初めの形。投稿する前に本人が直せる。</summary>
    public string ShareText { get; private set; } = "";

    const string Page = "https://hakkadaikon.github.io/SheepDerby/", HashTag = "#おっさん羊ダービー";

    public void ResetCup() => Array.Clear(points, 0, points.Length);

    /// <param name="round">グランプリの何戦目か（0 から）。1レースだけなら -1</param>
    public void Show(RaceSession session, int round, bool newRecord, Model.Settings.Record best)
    {
        var state = session.State;
        var rows = new ResultRow[state.Racers.Length];
        for (var i = 0; i < rows.Length; i++)
        {
            ref readonly var r = ref state.Racers[i];
            var gain = round >= 0 ? Score[r.Rank - 1] : 0;
            points[r.Rider] += gain;
            var entry = Roster.All[r.Rider];
            rows[r.Rank - 1] = new(r.Rank, r.Rider, entry.Rider.Name, entry.Sheep.Name, Format.Time(r.FinishTick), gain, round >= 0 ? points[r.Rider] : -1, i == session.LocalPlayer);
        }
        (Rows, Place, Winner, NewRecord) = (rows, state.Racers[session.LocalPlayer].Rank, rows[0].Rider, newRecord);
        Title = session.Simulation.Course.Name;
        Note = session.Config.TimeAttack
            ? newRecord ? "新記録！" : best is null ? "" : $"記録まで {Format.Difference(state.Racers[session.LocalPlayer].FinishTick - best.Total)}秒"
            : round >= 0 ? $"グランプリ 第{round + 1}戦" : "";
        var me = rows[Place - 1];
        ShareText = session.Config.TimeAttack
            ? Share($"{Title}のタイムアタックを {me.Time} で完走。{(newRecord ? "新記録！" : "")}", me, "")
            : Share($"{Title}で{rows.Length}頭中{Place}位！", me, "　" + me.Time);
    }

    /// <summary>グランプリの最終順位。同点なら、最後のレースで前にいたほうが上。</summary>
    public void ShowCup()
    {
        var rows = new List<ResultRow>(Rows);
        rows.Sort(static (a, b) => a.Points != b.Points ? b.Points.CompareTo(a.Points) : a.Place.CompareTo(b.Place));
        for (var i = 0; i < rows.Count; i++) rows[i] = rows[i] with { Place = i + 1, Gain = 0, Time = "" };
        Rows = rows;
        (Title, Note, Winner, NewRecord) = ("総合結果", "グランプリ 全3戦", rows[0].Rider, false);
        var me = rows.Find(static x => x.Local);
        Place = me.Place;
        ShareText = Share($"グランプリで総合{Place}位（{me.Points}点）！", me, "");
    }

    static string Share(string head, ResultRow me, string tail) => $"{head}\n{me.Name}＆{me.Sheep}{tail}\n\n{Page}\n{HashTag}";
}
