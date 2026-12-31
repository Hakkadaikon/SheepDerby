using System;
using R3;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Courses;
using SheepDerby.ViewModel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>写真の左に深緑の面を置く画面の土台。タイトル・乗り手選び・コース選びで使う。</summary>
public abstract class SideScreen : MenuScreen
{
    protected SideScreen(Transform parent, string name, Texture2D photo, Color tint, float width, Action<UiSound> sound) : base(parent, name, sound)
    {
        UiArt.Cover(Root, photo, tint);
        Stage = UiKit.Fill(Root, "Stage");
        Enter(UiKit.Slab(Root, "Edge", new(0, 0.5f), new(-600, 0), new(width + 570, 1500), UiKit.Yellow), new(-500, 0));
        Enter(UiKit.Slab(Root, "Side", new(0, 0.5f), new(-600, 0), new(width + 532, 1500), UiKit.Ink), new(-700, 0));
        Enter(UiKit.Slab(Root, "Line", new(0, 0.5f), new(width, 0), new(8, 1500), Color.white), new(-300, 0));
        Emblem(Root, new(0, 0), new(width * 0.27f, 200), width * 0.80f, UiKit.Hex(0x1A2E26));
    }

    /// <summary>深緑の面より奥。大きな絵を置く。</summary>
    protected RectTransform Stage { get; }

    protected override Vector2 Place(Vector2 at, Vector2 size) => at + new Vector2(UiKit.Along(at.y - size.y * 0.5f, 1080), 0);

    protected void Heading(string title, string english)
    {
        var head = Enter(UiKit.Rect(Root, "Head", new(0, 1), new(96, -34), new(800, 150)).Tilt(4), new(-400, 0));
        UiKit.Text(head, UiKit.Caps(english), new(0, 1), new(0, 0), new(800, 130), 128, Color.white).With(Fonts.Latin);
        var tag = UiKit.Slab(head, "Tag", new(0, 1), new(6, -118), new(330, 44), UiKit.Yellow);
        UiKit.Text(tag, title, new(0.5f, 0.5f), default, new(330, 44), 28, UiKit.Ink, TextAlignmentOptions.Center);
    }

    protected static void Run(ReactiveCommand<Unit> command) => command.Execute(Unit.Default);
}

public sealed class TitleScreen : SideScreen
{
    readonly TextMeshProUGUI caption;

    public TitleScreen(Transform parent, UiArt art, AppFlowViewModel flow, Action<UiSound> sound) : base(parent, "Title", art.title, new(0.94f, 0.94f, 0.94f), 930, sound)
    {
        // 牧場の写真の上を走る3組
        var hero = UiArt.Put(Stage, art.hero, new(1, 0), new(40, 40), new(1230, 886));
        Enter(hero.rectTransform, new(700, 0), 0.05f);
        var band = UiKit.Rect(Stage, "Band", new(1, 0), new(-50, 40), new(1000, 260)).Tilt(5);
        caption = UiKit.Text(band, "", new(1, 0), new(0, 0), new(1000, 230), 190, Color.white, TextAlignmentOptions.BottomRight).With(Fonts.Latin).Outlined(0.16f);

        var logo = Enter(UiKit.Rect(Root, "Logo", new(0, 1), new(84, -46), new(900, 400)).Tilt(5), new(-400, 0));
        UiKit.Text(logo, UiKit.Caps("Ossan Sheep Derby"), new(0, 1), new(6, -6), new(600, 50), 46, UiKit.Yellow).With(Fonts.Latin).characterSpacing = 6;
        UiKit.Text(logo, "おっさん", new(0, 1), new(-6, -42), new(700, 170), 142, Color.white).With(Fonts.Heading).characterSpacing = -4;
        var plate = UiKit.Slab(logo, "Plate", new(0, 1), new(70, -204), new(720, 150), UiKit.Yellow);
        UiKit.Text(plate, "羊ダービー", new(0.5f, 0.5f), new(0, 4), new(720, 170), 138, UiKit.Ink, TextAlignmentOptions.Center).With(Fonts.Heading).characterSpacing = -4;
        var tag = UiKit.Slab(logo, "Catch", new(0, 1), new(-22, -330), new(560, 48), Color.white);
        UiKit.Text(tag, "人生のコーナーを、羊で攻めろ。", new(0.5f, 0.5f), default, new(560, 48), 30, UiKit.Ink, TextAlignmentOptions.Center);

        (string, string, string, Action)[] rows =
        [
            ("グランプリ", "Grand Prix", "3つの牧場を続けて走り、合計点で優勝を決めます", () => flow.PlayCommand.Execute(GameMode.GrandPrix)),
            ("1レース", "One Race", "好きなコースで1回だけ走ります", () => flow.PlayCommand.Execute(GameMode.Single)),
            ("タイムアタック", "Time Attack", "1人で走って記録を縮めます。前の自分も一緒に走ります", () => flow.PlayCommand.Execute(GameMode.TimeAttack)),
            ("遊び方", "How to", "操作のしかたと、アイテムの効き目", () => flow.OpenCommand.Execute(AppPanel.HowTo)),
            ("設定", "Settings", "相手の強さ、周回数、音の大きさなど", () => flow.OpenCommand.Execute(AppPanel.Settings)),
            ("終わる", "Exit", "ゲームを閉じます", () => Run(flow.QuitCommand)),
        ];
        for (var i = 0; i < rows.Length; i++)
            Item(Root, rows[i].Item1, new(150, -476 - i * 74), new(600, 64), i == 0 ? 42 : 34, rows[i].Item3, () => { }, rows[i].Item4).Caption = rows[i].Item2;
        MenuItem.Chain(Items);
        Help = UiKit.Text(Root, "", new(0, 0), new(54, 44), new(780, 40), 25, UiKit.Yellow);
    }

    protected override void OnSelected(MenuItem item) => caption.text = UiKit.Caps(item.Caption);
}

/// <summary>乗り手選び。</summary>
public sealed class RiderScreen : SideScreen
{
    readonly BalanceFiles balance;
    readonly CueViewModel cues;
    readonly UiArt art;
    readonly RawImage portrait;
    readonly TextMeshProUGUI title, name, words, beast;
    readonly RectTransform[] bars = new RectTransform[4];
    int shown = -1;

    public RiderScreen(Transform parent, UiArt art, AppFlowViewModel flow, SettingsViewModel settings, BalanceFiles balance, CueViewModel cues, Action<UiSound> sound) : base(parent, "Rider", art.menu, new(0.80f, 0.82f, 0.80f), 760, sound)
    {
        (this.art, this.balance, this.cues) = (art, balance, cues);
        Heading("乗り手を選ぶ", "Riders");
        portrait = UiArt.Put(Stage, art.riders[0], new(1, 0), new(-20, 190), new(870, 870));
        Enter(portrait.rectTransform, new(500, 0));

        var card = Enter(UiKit.Rect(Stage, "Card", new(1, 0), new(-40, 36), new(1080, 250)), new(700, 0), 0.05f);
        UiKit.Slab(card, "Shade", new(0.5f, 0.5f), default, new(1080, 250), UiKit.Shade);
        title = UiKit.Text(card, "", new(0, 1), new(60, -18), new(500, 36), 26, UiKit.Yellow);
        name = UiKit.Text(card, "", new(0, 1), new(54, -48), new(560, 84), 66, Color.white).With(Fonts.Heading);
        words = UiKit.Text(card, "", new(0, 1), new(44, -138), new(560, 40), 28, Color.white);
        beast = UiKit.Text(card, "", new(0, 1), new(32, -186), new(560, 40), 28, UiKit.Yellow);
        string[] labels = ["速さ", "加速", "曲がり", "重さ"];
        for (var i = 0; i < labels.Length; i++)
        {
            var y = -34 - i * 50;
            UiKit.Text(card, labels[i], new(0, 1), new(620 - i * 10, y), new(110, 40), 26, Color.white);
            UiKit.Slab(card, "Bar", new(0, 1), new(730 - i * 10, y - 9), new(290, 22), new(1, 1, 1, 0.14f));
            bars[i] = UiKit.Slab(card, "Fill", new(0, 1), new(730 - i * 10, y - 9), new(290, 22), i == 3 ? UiKit.Gray : UiKit.Yellow);
        }
        for (var i = 0; i < Roster.All.Length; i++)
        {
            var (who, entry) = (i, Roster.All[i]);
            var row = Item(Root, entry.Rider.Name, new(170, -232 - i * 84), new(470, 76), 34, "決定で決まり。Esc / B でもどります", () => Run(flow.BackCommand), () => flow.PickRiderCommand.Execute(who));
            UiArt.Put(row.transform, art.faces[i], new(1, 0.5f), new(-16, 0), new(76, 76));
        }
        MenuItem.Chain(Items);
        Help = UiKit.Text(Root, "", new(0, 0), new(54, 40), new(700, 40), 25, UiKit.Yellow);
        settings.Rider.Subscribe(this, static (x, self) => self.first = x).AddTo(Root);
    }

    int first;
    protected override void OnShow() { shown = -1; Remember(Items[first].gameObject); }

    protected override void OnSelected(MenuItem item)
    {
        var i = Items.IndexOf(item);
        if (i < 0 || i == shown) return;
        if (shown >= 0) cues.Pick(i); // 開いた直後は、画面の案内の声を先に聞かせる
        shown = i;
        var (entry, row) = (Roster.All[i], balance.Balance.Rider(i));
        portrait.texture = art.riders[i];
        (title.text, name.text, words.text, beast.text) = (entry.Rider.Name == entry.Title ? "" : entry.Title, entry.Rider.Name, "「" + entry.Catch + "」", "羊：" + entry.Sheep.Name);
        // 差が分かるよう、いちばん低い値を短く、高い値を長く見せる
        for (var k = 0; k < 4; k++)
        {
            float Value(int who) { var r = balance.Balance.Rider(who); return k switch { 0 => r.Speed, 1 => r.Accel, 2 => r.Turn, _ => r.Weight }; }
            float low = float.MaxValue, high = 0;
            for (var n = 0; n < Roster.All.Length; n++) (low, high) = (Mathf.Min(low, Value(n)), Mathf.Max(high, Value(n)));
            bars[k].sizeDelta = new(290 * Mathf.Lerp(0.28f, 1, Mathf.InverseLerp(low, high, Value(i))), 22);
        }
    }
}

/// <summary>コース選び。相手の強さなども、ここで変えられる。</summary>
public sealed class CourseScreen : SideScreen
{
    readonly UiArt art;
    readonly CueViewModel cues;
    readonly RecordViewModel records;
    readonly AppFlowViewModel flow;
    readonly SettingsViewModel settings;
    readonly RawImage view;
    readonly TextMeshProUGUI name, caption, record;
    readonly CourseMap map;
    int shown = -1;

    public CourseScreen(Transform parent, UiArt art, AppFlowViewModel flow, SettingsViewModel settings, RecordViewModel records, CueViewModel cues, Action<UiSound> sound) : base(parent, "Course", art.menu, new(0.42f, 0.46f, 0.44f), 760, sound)
    {
        (this.art, this.flow, this.settings, this.records, this.cues) = (art, flow, settings, records, cues);
        Heading("コースを選ぶ", "Courses");
        var frame = Enter(UiKit.Rect(Stage, "Frame", new(1, 1), new(-50, -70), new(1060, 610)), new(700, 0));
        frame.Paint(Color.white);
        view = UiArt.Put(frame, art.courses[0], new(0.5f, 0.5f), default, new(1044, 594));
        map = UiKit.Rect(Stage, "Map", new(1, 0), new(-70, 40), new(330, 330)).gameObject.AddComponent<CourseMap>();
        name = UiKit.Text(Stage, "", new(1, 0), new(-430, 260), new(700, 90), 66, Color.white, TextAlignmentOptions.Right).With(Fonts.Heading);
        caption = UiKit.Text(Stage, "", new(1, 0), new(-450, 205), new(700, 44), 30, UiKit.Yellow, TextAlignmentOptions.Right);
        record = UiKit.Text(Stage, "", new(1, 0), new(-466, 130), new(700, 44), 32, Color.white, TextAlignmentOptions.Right);
        for (var i = 0; i < CourseCatalog.All.Length; i++)
        {
            var id = i;
            Item(Root, CourseCatalog.All[i].Name, new(170, -240 - i * 96), new(490, 84), 38, "決定でレースを始めます", () => Run(flow.BackCommand), () => flow.PickCourseCommand.Execute(id));
        }
        void Row(string label, string help, SettingProperty<int> x, Func<string> read) =>
            Item(Root, label, new(170, -568 - (Items.Count - 3) * 78), new(490, 68), 30, help, () => Run(flow.BackCommand), null, d => x.Set(x.Value + d), read);
        Row("相手の強さ", "3 でほどよく、5 は手ごわい相手です", settings.CpuLevel, () => new string('★', settings.CpuLevel.Value));
        Row("頭数", "自分を含めた数です", settings.Racers, () => $"{settings.Racers.Value}頭");
        Row("周回数", "タイムアタックは、いつも3周です", settings.Laps, () => $"{settings.Laps.Value}周");
        MenuItem.Chain(Items);
        Help = UiKit.Text(Root, "", new(0, 0), new(54, 40), new(700, 40), 25, UiKit.Yellow);
    }

    protected override void OnShow()
    {
        shown = -1;
        Remember(Items[settings.Course.Value].gameObject);
        // タイムアタックでは相手がいない
        var single = flow.Mode.Value is not GameMode.TimeAttack;
        for (var i = 3; i < Items.Count; i++) Items[i].gameObject.SetActive(single);
        MenuItem.Chain(single ? Items : Items.GetRange(0, 3));
        Show(settings.Course.Value, false);
    }

    protected override void OnSelected(MenuItem item)
    {
        var i = Items.IndexOf(item);
        if (i is >= 0 and < 3) Show(i, true);
    }

    void Show(int i, bool speak)
    {
        if (i == shown) return;
        shown = i;
        if (speak) cues.PickCourse(i);
        var course = CourseCatalog.All[i];
        (view.texture, name.text, caption.text) = (art.courses[i], course.Name, course.Caption);
        map.Course = course;
        record.text = $"1周 {course.Length:F0}m　最高記録 {(records.Best(i) is { } r ? $"{Format.Time(r.Total)}（{Roster.All[r.Rider].Rider.Name}）" : "まだ無し")}";
    }
}

public sealed class SettingsPanel : BoardPanel
{
    static string Percent(float v) => $"{Mathf.RoundToInt(v * 100)}%";
    static float Step(float v, int d) => Mathf.Round((v + d * 0.1f) * 10) / 10;

    public SettingsPanel(Transform parent, AppFlowViewModel flow, SettingsViewModel s, Action<UiSound> sound) : base(parent, "設定", "Settings", new(1100, 890), UiKit.Violet, sound)
    {
        var y = -140f;
        void Row(string label, string help, Action<int> adjust, Func<string> read, Action submit = null)
        {
            Item(Board, label, new(48, y), new(1004, 74), 36, help, () => flow.BackCommand.Execute(Unit.Default), submit, adjust, read);
            y -= 83;
        }
        Row("相手の強さ", "3 でほどよく、5 は手ごわい相手です。次のレースから変わります", d => s.CpuLevel.Set(s.CpuLevel.Value + d), () => new string('★', s.CpuLevel.Value));
        Row("頭数", "1レースのときの、自分を含めた数です", d => s.Racers.Set(s.Racers.Value + d), () => $"{s.Racers.Value}頭");
        Row("周回数", "グランプリと1レースの周回数です", d => s.Laps.Set(s.Laps.Value + d), () => $"{s.Laps.Value}周");
        Row("効果音の大きさ", "0% で消音します", d => s.SfxVolume.Set(Step(s.SfxVolume.Value, d)), () => Percent(s.SfxVolume.Value));
        Row("声の大きさ", "実況と乗り手の声。0% で消音します", d => s.VoiceVolume.Set(Step(s.VoiceVolume.Value, d)), () => Percent(s.VoiceVolume.Value));
        Row("カメラの揺れ", "酔いやすいときは下げてください。0% で揺れません", d => s.CameraShake.Set(Step(s.CameraShake.Value, d)), () => Percent(s.CameraShake.Value));
        Row("もどる", "変えた内容は自動で保存されます", null, null, () => flow.BackCommand.Execute(Unit.Default));
        MenuItem.Chain(Items);
    }
}

public sealed class HowToPanel : BoardPanel
{
    public HowToPanel(Transform parent, UiArt art, AppFlowViewModel flow, BalanceFiles balance, Action<UiSound> sound) : base(parent, "遊び方", "How to", new(1380, 930), UiKit.Blue, sound)
    {
        var y = -138f;
        void Line(string label, string keys, string pad, Color color, float size = 27)
        {
            UiKit.Text(Board, label, new(0, 1), At(48, y), new(260, 40), size, color);
            UiKit.Text(Board, keys, new(0, 1), At(300, y), new(200, 40), size, color);
            UiKit.Text(Board, pad, new(0, 1), At(486, y), new(230, 40), size, color);
            y -= 45;
        }
        Line("操作", "キーボード", "ゲームパッド", UiKit.Yellow, 24);
        Line("曲がる", "A D / ← →", "左スティック", Color.white);
        foreach (var x in LocalInput.Map) Line(x.Name, x.Keys, x.Pad == "右スティック押し込み" ? "右スティック押す" : x.Pad, Color.white);
        Line("一時停止", "Esc", "START", Color.white);

        y = -138f;
        UiKit.Text(Board, "牧場アイテム", new(0, 1), At(770, y), new(400, 40), 24, UiKit.Yellow);
        y -= 46;
        foreach (var x in balance.Balance.Items)
        {
            UiArt.Put(Board, art[x.Id], new(0, 1), At(766, y + 2), new(58, 58));
            UiKit.Text(Board, x.Label, new(0, 1), At(838, y + 2), new(400, 34), 27, Color.white);
            UiKit.Text(Board, x.Help, new(0, 1), At(838, y - 30), new(500, 28), 21, UiKit.Gray);
            y -= 63;
        }
        y = -590f;
        foreach (var tip in (string[])[
            "● 跳ねて着地する瞬間にハンドルを切っていると、ドリフトになります。火花が 青 → 橙 → 桃 と育ってから離すと加速します。",
            "● 頭突きは黄色い「元気」を使います。横に並んだ相手を柵まで飛ばし、道の干し草も突き破れます。",
            "● 合図の「1」が消える直前に走り始めると、ロケットスタート。早すぎると出遅れます。",
            "● クローバーは加速、ぬかるみは減速。前の羊の真後ろに付くと、風よけになって加速します。"])
        {
            UiKit.Text(Board, tip, new(0, 1), At(48, y), new(1290, 36), 23, Color.white);
            y -= 41;
        }
        Item(Board, "もどる", new(48, -778), new(1284, 70), 34, "", () => flow.BackCommand.Execute(Unit.Default), () => flow.BackCommand.Execute(Unit.Default));
    }
}

public sealed class PauseScreen : BoardPanel
{
    readonly AppFlowViewModel flow;

    public PauseScreen(Transform parent, AppFlowViewModel flow, Action<UiSound> sound) : base(parent, "一時停止", "Pause", new(860, 640), UiKit.Yellow, sound)
    {
        this.flow = flow;
        var y = -140f;
        foreach (var (name, help, submit) in ((string, string, Action)[])[
            ("つづける", "レースにもどります", () => flow.ResumeCommand.Execute(Unit.Default)),
            ("やりなおす", "スタートからやりなおします", () => flow.RetryCommand.Execute(Unit.Default)),
            ("遊び方", "操作のしかたを見ます", () => flow.OpenCommand.Execute(AppPanel.HowTo)),
            ("設定", "音の大きさなどを変えます", () => flow.OpenCommand.Execute(AppPanel.Settings)),
            ("タイトルへ", "レースをやめて、タイトルにもどります", () => flow.BackToTitleCommand.Execute(Unit.Default))])
        {
            Item(Board, name, new(48, y), new(764, 74), 36, help, () => flow.ResumeCommand.Execute(Unit.Default), submit);
            y -= 83;
        }
        MenuItem.Chain(Items);
    }

    protected override bool RememberSelection => false;

    protected override void OnShow()
    {
        // グランプリの途中では、やりなおせない
        Items[1].gameObject.SetActive(!flow.InCup);
        MenuItem.Chain(flow.InCup ? Items.FindAll(static x => x.Label != "やりなおす") : Items);
    }
}

/// <summary>レースの結果と、グランプリの総合結果。</summary>
public sealed class ResultScreen : MenuScreen
{
    readonly ResultViewModel result;
    readonly AppFlowViewModel flow;
    readonly UiArt art;
    readonly Action<UiSound> sound;
    readonly bool cup;
    readonly RectTransform list;
    readonly TextMeshProUGUI title, note, place, suffix;
    readonly RawImage winner;

    public ResultScreen(Transform parent, UiArt art, AppFlowViewModel flow, ResultViewModel result, bool cup, Action<UiSound> sound) : base(parent, cup ? "Cup" : "Result", sound)
    {
        (this.result, this.flow, this.art, this.sound, this.cup) = (result, flow, art, sound, cup);
        if (cup) UiArt.Cover(Root, art.title, new(0.62f, 0.66f, 0.62f));
        else UiKit.Fill(Root, "Dim").Paint(new(0, 0, 0, 0.35f), raycast: true);
        winner = UiArt.Put(Root, art.riders[0], new(0, 0), new(-10, -20), new(820, 820));
        Enter(winner.rectTransform, new(-600, 0));
        Enter(UiKit.Slab(Root, "Accent", new(1, 0.5f), new(560, 0), new(1690, 1500), UiKit.Yellow), new(900, 0));
        Enter(UiKit.Slab(Root, "Side", new(1, 0.5f), new(600, 0), new(1690, 1500), UiKit.Ink), new(900, 0));
        var head = Enter(UiKit.Rect(Root, "Head", new(0, 1), new(56, -30), new(760, 300)).Tilt(4), new(-500, 0));
        place = UiKit.Text(head, "", new(0, 1), new(0, 0), new(400, 260), 270, UiKit.Yellow).With(Fonts.Latin).Outlined(0.16f);
        suffix = UiKit.Text(head, "", new(0, 1), new(140, -140), new(600, 90), 74, Color.white).With(Fonts.Heading).Outlined();
        title = UiKit.Text(Root, "", new(1, 1), new(-60, -34), new(1000, 70), 50, Color.white, TextAlignmentOptions.Right).With(Fonts.Heading);
        note = UiKit.Text(Root, "", new(1, 1), new(-70, -102), new(1000, 44), 32, UiKit.Yellow, TextAlignmentOptions.Right);
        list = UiKit.Rect(Root, "List", new(1, 1), new(-56, -164), new(1040, 640));

        void Add(string name, Action submit)
        {
            var i = Items.Count;
            Item(Root, name, new(-1010 + i * 330 + (cup ? 330 : 0), 118), new(300, 72), 32, "", () => flow.BackCommand.Execute(Unit.Default), submit);
            var r = (RectTransform)Items[i].transform;
            r.anchorMin = r.anchorMax = new(1, 0);
        }
        Add(cup ? "タイトルへ" : "つぎへ", () => flow.NextCommand.Execute(Unit.Default));
        if (!cup)
        {
            Add("もう一度", () => flow.RetryCommand.Execute(Unit.Default));
            Add("タイトルへ", () => flow.BackToTitleCommand.Execute(Unit.Default));
        }
        Row(Items);
    }

    /// <summary>横に並べてつなぐ。</summary>
    static void Row(System.Collections.Generic.List<MenuItem> items)
    {
        for (var i = 0; i < items.Count; i++)
            items[i].navigation = new() { mode = Navigation.Mode.Explicit, selectOnLeft = items[(i + items.Count - 1) % items.Count], selectOnRight = items[(i + 1) % items.Count] };
    }

    protected override bool RememberSelection => false;

    protected override void OnShow()
    {
        if (!cup) { Items[1].gameObject.SetActive(!flow.InCup); Row(flow.InCup ? Items.FindAll(static x => x.Label != "もう一度") : Items); }
        (title.text, note.text) = (result.Title, result.Note);
        var alone = result.Rows.Count == 1;
        place.text = alone ? "" : result.Place.ToString();
        suffix.text = alone ? result.NewRecord ? "新記録！" : "完走" : cup && result.Place == 1 ? "位　優勝！" : "位";
        suffix.rectTransform.anchoredPosition = new(alone ? 10 : 150, -140);
        winner.texture = art.riders[result.Winner];
        UiKit.Clear(list);
        for (var i = 0; i < result.Rows.Count; i++)
        {
            var x = result.Rows[i];
            var y = -i * 80f;
            var shift = UiKit.Along(y - 200, 1080);
            var row = UiKit.Slab(list, "Row", new(0, 1), new(shift - 20, y), new(1000, 72), x.Local ? UiKit.Yellow : new(1, 1, 1, i % 2 == 0 ? 0.07f : 0.035f));
            var color = x.Local ? UiKit.Ink : Color.white;
            UiKit.Text(row, x.Place.ToString(), new(0, 0.5f), new(24, 0), new(70, 70), 56, color, TextAlignmentOptions.Center).With(Fonts.Latin);
            UiArt.Put(row, art.faces[x.Rider], new(0, 0.5f), new(104, 0), new(70, 70));
            UiKit.Text(row, x.Name, new(0, 0.5f), new(192, 0), new(300, 70), 34, color);
            UiKit.Text(row, x.Sheep, new(0, 0.5f), new(440, 0), new(250, 70), 23, x.Local ? UiKit.Ink : UiKit.Gray);
            if (x.Time != "") UiKit.Text(row, x.Time, new(1, 0.5f), new(x.Points >= 0 ? -210 : -40, 0), new(200, 70), 38, color, TextAlignmentOptions.Right).With(Fonts.Latin);
            if (x.Points >= 0) UiKit.Text(row, x.Gain > 0 ? $"<size=60%>+{x.Gain}</size>  {x.Points}" : x.Points.ToString(), new(1, 0.5f), new(-34, 0), new(180, 70), 48, color, TextAlignmentOptions.Right).With(Fonts.Latin);
        }
        sound(result.Place <= 3 ? UiSound.Win : UiSound.Lose);
    }
}
