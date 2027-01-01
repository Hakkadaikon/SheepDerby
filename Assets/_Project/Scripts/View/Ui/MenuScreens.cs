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

/// <summary>写真の上に、題と縦のメニューを左に並べる画面の土台。タイトル・乗り手選び・コース選びで使う。</summary>
public abstract class SideScreen : MenuScreen
{
    protected const float Left = 84;

    protected SideScreen(Transform parent, string name, Texture2D photo, Icon icon, string small, string title, float titleSize, Action<UiSound> sound) : base(parent, name, sound)
    {
        UiArt.Cover(Root, photo, new(0.86f, 0.90f, 0.92f));
        // 左の文字とボタンの後ろだけを沈める
        UiKit.Fill(Root, "Shade").Paint(UiKit.Ink.Alpha(0.80f), Icons.Fade);
        Stage = UiKit.Fill(Root, "Stage");
        var head = Enter(UiKit.Rect(Root, "Head", new(0, 1), new(Left, -52), new(1000, 140)), new(-80, 0));
        UiKit.Symbol(head, icon, new(0, 0.5f), new(0, 4), 112, UiKit.Paper);
        UiKit.Text(head, small, new(0, 1), new(136, -4), new(800, 40), 32, UiKit.Cyan).With(Fonts.Latin).characterSpacing = 5;
        UiKit.Text(head, title, new(0, 1), new(134, -42), new(900, 90), titleSize, UiKit.Paper);
        UiKit.Rule(head, new(0, 0), new(0, -4), 760, fade: true);
        var foot = UiKit.Rect(Root, "Foot", new(0, 0), new(Left, 44), new(1000, 44));
        Help = UiKit.Text(foot, "", new(0, 0.5f), default, new(1000, 44), 25, UiKit.Pale);
    }

    /// <summary>左のメニューより奥。大きな絵を置く。</summary>
    protected RectTransform Stage { get; }

    /// <summary>左に縦に並ぶボタン。</summary>
    protected MenuItem Tab(int index, string text, Icon? icon, string help, Action cancel, Action submit, float width = 430, float height = 92, Texture2D face = null)
    {
        var item = Button(Root, text, icon, new(0, 1), new(Left, -222 - index * (height + 12)), new(width, height), 31, help, cancel, submit, face);
        Enter((RectTransform)item.transform, new(-60 - index * 18, 0));
        return item;
    }

    protected void Back(AppFlowViewModel flow)
    {
        var item = Button(Root, "もどる", Icon.Back, new(0, 0), new(Left, 108), new(430, 72), 28, "前の画面へもどります（Esc / B）", () => Run(flow.BackCommand), () => Run(flow.BackCommand));
        Enter((RectTransform)item.transform, new(-120, 0));
    }
}

public sealed class TitleScreen : SideScreen
{
    public TitleScreen(Transform parent, UiArt art, AppFlowViewModel flow, Action<UiSound> sound) : base(parent, "Title", art.title, Icon.Sheep, "OSSAN SHEEP DERBY", "おっさん羊ダービー", 72, sound)
    {
        // 牧場の写真の上を走る3組
        Enter(UiArt.Put(Stage, art.hero, new(1, 0), new(30, -20), new(1390, 1001)).rectTransform, new(260, 0));
        (string, Icon, string, Action)[] rows =
        [
            ("グランプリ", Icon.Trophy, "3つの牧場を続けて走り、合計点で優勝を決めます", () => flow.PlayCommand.Execute(GameMode.GrandPrix)),
            ("1レース", Icon.Flag, "好きなコースで1回だけ走ります", () => flow.PlayCommand.Execute(GameMode.Single)),
            ("タイムアタック", Icon.Watch, "1人で走って記録を縮めます。前の自分も一緒に走ります", () => flow.PlayCommand.Execute(GameMode.TimeAttack)),
            ("遊び方", Icon.Book, "操作のしかたと、アイテムの効き目", () => flow.OpenCommand.Execute(AppPanel.HowTo)),
            ("設定", Icon.Gear, "相手の強さ、周回数、音の大きさなど", () => flow.OpenCommand.Execute(AppPanel.Settings)),
            ("終わる", Icon.Exit, "ゲームを閉じます", () => Run(flow.QuitCommand)),
        ];
        if (Web.Is) rows = rows[..^1]; // ブラウザではタブを閉じれば終わる
        for (var i = 0; i < rows.Length; i++) Tab(i, rows[i].Item1, rows[i].Item2, rows[i].Item3, null, rows[i].Item4);
        MenuItem.Chain(Items);
    }
}

/// <summary>乗り手選び。</summary>
public sealed class RiderScreen : SideScreen
{
    static readonly (string Name, Icon Icon)[] Stats = [("速さ", Icon.Bolt), ("加速", Icon.Play), ("曲がり", Icon.Retry), ("重さ", Icon.Sheep)];

    readonly BalanceFiles balance;
    readonly CueViewModel cues;
    readonly UiArt art;
    readonly RawImage portrait;
    readonly TextMeshProUGUI title, name, words, beast;
    readonly (Bar Bar, TextMeshProUGUI Number)[] bars = new (Bar, TextMeshProUGUI)[4];
    int shown = -1, first;

    public RiderScreen(Transform parent, UiArt art, AppFlowViewModel flow, SettingsViewModel settings, BalanceFiles balance, CueViewModel cues, Action<UiSound> sound) : base(parent, "Rider", art.menu, Icon.Sheep, "SELECT RIDER", "乗り手を選ぶ", 58, sound)
    {
        (this.art, this.balance, this.cues) = (art, balance, cues);
        portrait = UiArt.Put(Stage, art.riders[0], new(0.5f, 0), new(48, 0), new(960, 960));
        Enter(portrait.rectTransform, new(160, 0));

        var card = Enter(UiKit.Panel(Stage, "Card", new(1, 0.5f), new(-70, -14), new(500, 700)), new(160, 0));
        UiKit.Text(card, "乗り手のデータ", new(0, 1), new(36, -28), new(400, 36), 26, UiKit.Cyan);
        title = UiKit.Text(card, "", new(0, 1), new(36, -76), new(430, 32), 24, UiKit.Dim);
        name = UiKit.Text(card, "", new(0, 1), new(36, -106), new(430, 66), 48, UiKit.Paper);
        words = UiKit.Text(card, "", new(0, 1), new(36, -180), new(430, 76), 25, UiKit.Pale, TextAlignmentOptions.TopLeft);
        words.textWrappingMode = TextWrappingModes.Normal;
        UiKit.Rule(card, new(0.5f, 1), new(0, -268), 428);
        for (var i = 0; i < Stats.Length; i++)
        {
            var y = -294 - i * 74;
            UiKit.Symbol(card, Stats[i].Icon, new(0, 1), new(36, y - 6), 44, UiKit.Pale);
            UiKit.Text(card, Stats[i].Name, new(0, 1), new(98, y), new(200, 34), 24, UiKit.Paper);
            bars[i] = (UiKit.Bar(card, new(0, 1), new(98, y - 40), new(366, 11), UiKit.Cyan), UiKit.Text(card, "", new(1, 1), new(-36, y), new(120, 34), 30, UiKit.Cyan, TextAlignmentOptions.Right).With(Fonts.Latin));
        }
        UiKit.Rule(card, new(0.5f, 1), new(0, -600), 428);
        beast = UiKit.Text(card, "", new(0, 1), new(36, -620), new(430, 44), 26, UiKit.Dim);

        for (var i = 0; i < Roster.All.Length; i++)
        {
            var who = i;
            Tab(i, Roster.All[i].Rider.Name, null, "決定で決まり。Esc / B でもどります", () => Run(flow.BackCommand), () => flow.PickRiderCommand.Execute(who), 400, 76, art.faces[i]);
        }
        MenuItem.Chain(Items);
        settings.Rider.Subscribe(this, static (x, self) => self.first = x).AddTo(Root);
    }

    protected override void OnShow() { shown = -1; Remember(Items[first].gameObject); }

    protected override void OnSelected(MenuItem item)
    {
        var i = Items.IndexOf(item);
        if (i < 0 || i == shown) return;
        if (shown >= 0) cues.Pick(i); // 開いた直後は、画面の案内の声を先に聞かせる
        shown = i;
        var entry = Roster.All[i];
        portrait.texture = art.riders[i];
        (title.text, name.text, words.text, beast.text) = (entry.Title, entry.Rider.Name, "「" + entry.Catch + "」", "相棒　" + entry.Sheep.Name);
        // 差が分かるよう、いちばん低い値を短く、高い値を長く見せる
        for (var k = 0; k < 4; k++)
        {
            float Value(int who) { var r = balance.Balance.Rider(who); return k switch { 0 => r.Speed, 1 => r.Accel, 2 => r.Turn, _ => r.Weight }; }
            float low = float.MaxValue, high = 0;
            for (var n = 0; n < Roster.All.Length; n++) (low, high) = (Mathf.Min(low, Value(n)), Mathf.Max(high, Value(n)));
            var ratio = Mathf.Lerp(0.28f, 1, Mathf.InverseLerp(low, high, Value(i)));
            bars[k].Bar.Set(ratio);
            bars[k].Number.text = Mathf.RoundToInt(ratio * 100).ToString();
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
    readonly RectTransform options;
    readonly TextMeshProUGUI name, caption, length, record;
    readonly CourseMap map;
    int shown = -1;

    public CourseScreen(Transform parent, UiArt art, AppFlowViewModel flow, SettingsViewModel settings, RecordViewModel records, CueViewModel cues, Action<UiSound> sound) : base(parent, "Course", art.menu, Icon.Flag, "SELECT COURSE", "コースを選ぶ", 58, sound)
    {
        (this.art, this.flow, this.settings, this.records, this.cues) = (art, flow, settings, records, cues);
        var frame = Enter(UiKit.Panel(Stage, "Frame", new(1, 1), new(-70, -60), new(1200, 960)), new(160, 0));
        view = UiArt.Put(frame, art.courses[0], new(0, 1), new(28, -28), new(1144, 484));
        view.uvRect = new(0, 0.12f, 1, 0.752f);
        name = UiKit.Text(frame, "", new(0, 1), new(36, -532), new(700, 66), 46, UiKit.Paper);
        caption = UiKit.Text(frame, "", new(0, 1), new(36, -596), new(700, 38), 25, UiKit.Dim);
        UiKit.Text(frame, "1周の長さ", new(1, 1), new(-250, -540), new(200, 30), 21, UiKit.Dim, TextAlignmentOptions.Right);
        length = UiKit.Text(frame, "", new(1, 1), new(-250, -568), new(260, 60), 48, UiKit.Cyan, TextAlignmentOptions.Right).With(Fonts.Latin);
        UiKit.Text(frame, "最高記録", new(1, 1), new(-36, -540), new(200, 30), 21, UiKit.Dim, TextAlignmentOptions.Right);
        record = UiKit.Text(frame, "", new(1, 1), new(-36, -568), new(200, 60), 48, UiKit.Cyan, TextAlignmentOptions.Right).With(Fonts.Latin);
        UiKit.Rule(frame, new(0.5f, 1), new(0, -648), 1128);
        map = UiKit.Rect(frame, "Map", new(1, 0), new(-60, 26), new(250, 250)).gameObject.AddComponent<CourseMap>();
        options = UiKit.Rect(frame, "Options", new(0, 0), new(28, 28), new(780, 270));
        UiKit.Text(options, "レースの設定", new(0, 1), new(8, 0), new(400, 36), 25, UiKit.Cyan);

        for (var i = 0; i < CourseCatalog.All.Length; i++)
        {
            var id = i;
            Tab(i, CourseCatalog.All[i].Name, Icon.Flag, "決定でレースを始めます", () => Run(flow.BackCommand), () => flow.PickCourseCommand.Execute(id));
        }
        void Option(string label, string help, Choice choice) =>
            Row(options, label, new(0, -48 - (Items.Count - 3) * 74), new(780, 66), 520, 26, help, () => Run(flow.BackCommand), choice);
        Option("相手の強さ", "3 でほどよく、5 は手ごわい相手です", Choice.Of(settings.CpuLevel));
        Option("頭数", "自分を含めた数です", Choice.Of(settings.Racers));
        Option("周回数", "このレースで走る周の数です", Choice.Of(settings.Laps));
        Back(flow);
        MenuItem.Chain(Items);
    }

    protected override void OnShow()
    {
        shown = -1;
        Remember(Items[settings.Course.Value].gameObject);
        // タイムアタックでは相手がいない
        var single = flow.Mode.Value is not GameMode.TimeAttack;
        options.gameObject.SetActive(single);
        MenuItem.Chain(single ? Items : [Items[0], Items[1], Items[2], Items[^1]]);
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
        length.text = $"{course.Length:F0} m";
        record.text = records.Best(i) is { } r ? Format.Time(r.Total) : Format.Time(0);
    }
}

public sealed class SettingsPanel : BoardPanel
{
    const float Side = 190, Wide = 700, High = 60;

    readonly (int First, Glass Plate, Image Symbol, TextMeshProUGUI Text)[] tabs = new (int, Glass, Image, TextMeshProUGUI)[3];

    public SettingsPanel(Transform parent, AppFlowViewModel flow, SettingsViewModel s, Action<UiSound> sound) : base(parent, "設定", "SETTINGS", Icon.Gear, new(980, 930), sound)
    {
        UiKit.Rect(Board, "Split", new(0, 1), new(Side + 28, -HeadHeight), new(2, 700)).Paint(UiKit.Cyan.Alpha(0.32f));
        var y = -HeadHeight - 22;
        void Group(int index, string title, Icon icon, params (string Label, string Help, Choice Choice)[] rows)
        {
            var tab = UiKit.Rect(Board, title, new(0, 1), new(28, -HeadHeight - 22 - index * 156), new(Side - 20, 144));
            var plate = tab.Key();
            var symbol = UiKit.Symbol(tab, icon, new(0.5f, 1), new(0, -24), 62, UiKit.Dim);
            tabs[index] = (Items.Count, plate, symbol, UiKit.Text(tab, title, new(0.5f, 0), new(0, 14), new(Side - 20, 34), 23, UiKit.Dim, TextAlignmentOptions.Center));
            // 押すと、その組の先頭の行へ移る。キーボードでは上下だけで全部の行を回れるので、選ぶ対象にはしない
            var press = tab.gameObject.AddComponent<Button>();
            (press.transition, press.navigation) = (Selectable.Transition.None, new() { mode = Navigation.Mode.None });
            var first = Items.Count;
            press.onClick.AddListener(() => Items[first].Select());

            Section(Board, title, new(Side + 56, y), Wide - 12);
            y -= 48;
            foreach (var (label, help, choice) in rows)
            {
                Row(Board, label, new(Side + 48, y), new(Wide, High), 420, 25, help, () => Run(flow.BackCommand), choice);
                y -= High + 4;
            }
            y -= 16;
        }
        Group(0, "レース", Icon.Flag,
            ("相手の強さ", "3 でほどよく、5 は手ごわい相手です。次のレースから変わります", Choice.Of(s.CpuLevel)),
            ("頭数", "1レースのときの、自分を含めた数です", Choice.Of(s.Racers)),
            ("周回数", "グランプリと1レースの周回数です", Choice.Of(s.Laps)));
        Group(1, "音", Icon.Speaker,
            ("効果音", "0 で消音します", Choice.Percent(s.SfxVolume)),
            ("声", "実況と乗り手の声。0 で消音します", Choice.Percent(s.VoiceVolume)));
        Group(2, "カメラ", Icon.Camera,
            ("揺れ", "酔いやすいときは下げてください。0 で揺れません", Choice.Percent(s.CameraShake)));
        if (Web.Is) Button(Board, "結果を送る Nostr のリレー", null, new(0, 1), new(Side + 48, y), new(Wide, High), 25, "結果を共有するときの送り先を変えます", () => Run(flow.BackCommand), Web.OpenRelays);
        const float half = (Wide - 16) / 2;
        Button(Board, "初期設定にもどす", null, new(0, 0), new(Side + 48, 74), new(half, 70), 26, "この画面の設定を、すべて初めの値にもどします", () => Run(flow.BackCommand), () => { s.Reset(); foreach (var x in Items) x.Refresh(); });
        Button(Board, "決定", null, new(0, 0), new(Side + 48 + half + 16, 74), new(half, 70), 26, "変えた内容は自動で保存されます", () => Run(flow.BackCommand), () => Run(flow.BackCommand));
        MenuItem.Chain(Items);
        // 下のボタンは横に並んでいるので、左右でも行き来できるようにする
        Items[^2].navigation = Items[^2].navigation with { selectOnRight = Items[^1] };
        Items[^1].navigation = Items[^1].navigation with { selectOnLeft = Items[^2] };
    }

    protected override void OnSelected(MenuItem item)
    {
        var at = Items.IndexOf(item);
        for (var i = 0; i < tabs.Length; i++)
        {
            var on = at >= tabs[i].First && at < (i + 1 < tabs.Length ? tabs[i + 1].First : Items.Count - (Web.Is ? 3 : 2));
            tabs[i].Plate.Light(on);
            tabs[i].Symbol.color = tabs[i].Text.color = on ? Color.white : UiKit.Dim;
        }
    }
}

public sealed class HowToPanel : BoardPanel
{
    public HowToPanel(Transform parent, UiArt art, AppFlowViewModel flow, BalanceFiles balance, Action<UiSound> sound) : base(parent, "遊び方", "HOW TO PLAY", Icon.Book, new(1480, 950), sound)
    {
        const float top = -HeadHeight - 22, right = 770;
        Section(Board, "操作", new(Margin, top), 680);
        UiKit.Text(Board, "キーボード", new(0, 1), new(300, top), new(200, 34), 20, UiKit.Dim);
        UiKit.Text(Board, "ゲームパッド", new(0, 1), new(510, top), new(200, 34), 20, UiKit.Dim);
        var y = top - 54;
        void Line(string label, string keys, string pad)
        {
            UiKit.Text(Board, label, new(0, 1), new(Margin, y), new(260, 38), 24, UiKit.Paper);
            var x = 300f;
            foreach (var key in keys.Split(" / ")) x += UiKit.KeyCap(Board, key, new(0, 1), new(x, y - 1)) + 8;
            UiKit.Text(Board, pad, new(0, 1), new(510, y), new(220, 38), 22, UiKit.Pale);
            y -= 49;
        }
        Line("曲がる", "A / D / ← / →", "左スティック");
        foreach (var x in LocalInput.Map) Line(x.Name, x.Keys, x.Pad);
        Line("一時停止", "Esc", "START");

        Section(Board, "アイテム", new(right, top), 670);
        y = top - 52;
        foreach (var x in balance.Balance.Items)
        {
            UiArt.Put(Board, art[x.Id], new(0, 1), new(right, y + 2), new(60, 60));
            UiKit.Text(Board, x.Label, new(0, 1), new(right + 78, y), new(400, 32), 24, UiKit.Paper);
            UiKit.Text(Board, x.Help, new(0, 1), new(right + 78, y - 31), new(580, 28), 19, UiKit.Dim);
            y -= 67;
        }

        Section(Board, "コツ", new(Margin, -606), 1400);
        y = -656;
        foreach (var (word, tip) in ((string, string)[])[
            ("ドリフト", "跳ねて着地する瞬間にハンドルを切る。火花が 青 → 橙 → 桃 と育ってから離すと加速します"),
            ("頭突き", "「元気」を使います。横に並んだ相手を柵まで飛ばし、道の干し草も突き破れます"),
            ("スタート", "合図の「1」が消える直前に走り始めると、ロケットスタート。早すぎると出遅れます"),
            ("道", "クローバーは加速、ぬかるみは減速。前の羊の真後ろに付くと、風よけになって加速します"),
            ("スマホ", "走るのは自動。画面の左側を横にすべらせて曲がり、右側のボタンで ドリフト・頭突き・アイテム を使います")])
        {
            UiKit.Text(Board, word, new(0, 1), new(Margin, y), new(160, 36), 22, UiKit.Pale);
            UiKit.Text(Board, tip, new(0, 1), new(Margin + 140, y), new(1240, 36), 21, UiKit.Paper);
            y -= 38;
        }
        Button(Board, "もどる", null, new(0.5f, 0), new(0, 32), new(420, 68), 27, "", () => Run(flow.BackCommand), () => Run(flow.BackCommand));
    }
}

public sealed class PauseScreen : BoardPanel
{
    readonly AppFlowViewModel flow;

    public PauseScreen(Transform parent, AppFlowViewModel flow, Action<UiSound> sound) : base(parent, "一時停止", "PAUSE", Icon.Watch, new(640, 680), sound)
    {
        this.flow = flow;
        var y = -HeadHeight - 26;
        foreach (var (name, icon, help, submit) in ((string, Icon, string, Action)[])[
            ("つづける", Icon.Play, "レースにもどります", () => Run(flow.ResumeCommand)),
            ("やりなおす", Icon.Retry, "スタートからやりなおします", () => Run(flow.RetryCommand)),
            ("遊び方", Icon.Book, "操作のしかたを見ます", () => flow.OpenCommand.Execute(AppPanel.HowTo)),
            ("設定", Icon.Gear, "音の大きさなどを変えます", () => flow.OpenCommand.Execute(AppPanel.Settings)),
            ("タイトルへ", Icon.Exit, "レースをやめて、タイトルにもどります", () => Run(flow.BackToTitleCommand))])
        {
            Button(Board, name, icon, new(0, 1), new(Margin, y), new(640 - Margin * 2, 82), 29, help, () => Run(flow.ResumeCommand), submit);
            y -= 94;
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
        if (cup) UiArt.Cover(Root, art.title, new(0.62f, 0.66f, 0.68f));
        else UiKit.Fill(Root, "Dim").Paint(new(0, 0.03f, 0.05f, 0.45f), raycast: true);
        winner = UiArt.Put(Root, art.riders[0], new(0, 0), new(-10, -30), new(830, 830));
        Enter(winner.rectTransform, new(-160, 0));
        var head = Enter(UiKit.Rect(Root, "Head", new(0, 1), new(80, -44), new(760, 220)), new(-80, 0));
        place = UiKit.Text(head, "", new(0, 1), new(0, 20), new(400, 230), 220, UiKit.Cyan).With(Fonts.Latin).Outlined(0.1f);
        suffix = UiKit.Text(head, "", new(0, 1), new(150, -108), new(600, 80), 60, UiKit.Paper).Outlined(0.14f);

        var board = Enter(UiKit.Panel(Root, "Board", new(1, 0.5f), new(-60, 0), new(1100, 960)), new(160, 0));
        UiKit.Symbol(board, cup ? Icon.Trophy : Icon.Flag, new(0, 1), new(36, -26), 56, UiKit.Cyan);
        title = UiKit.Text(board, "", new(0, 1), new(110, -24), new(600, 60), 40, UiKit.Paper);
        note = UiKit.Text(board, "", new(1, 1), new(-36, -28), new(500, 56), 25, UiKit.Dim, TextAlignmentOptions.Right);
        UiKit.Rule(board, new(0.5f, 1), new(0, -100), 1052);
        list = UiKit.Rect(board, "List", new(0.5f, 1), new(0, -118), new(1040, 700));

        var count = (cup ? 1 : 3) + (Web.Is ? 1 : 0);
        var wide = (1040 - 10f * (count - 1)) / count;
        void Add(string name, Action submit) =>
            Button(board, name, null, new(0, 0), new(30 + Items.Count * (wide + 10), 32), new(wide, 74), 28, "", () => Run(flow.BackCommand), submit);
        Add(cup ? "タイトルへ" : "つぎへ", () => Run(flow.NextCommand));
        if (!cup)
        {
            Add("もう一度", () => Run(flow.RetryCommand));
            Add("タイトルへ", () => Run(flow.BackToTitleCommand));
        }
        if (Web.Is) Add("共有", () => Web.Share(result.ShareText));
        MenuItem.ChainRow(Items);
    }

    protected override bool RememberSelection => false;

    protected override void OnShow()
    {
        if (!cup) { Items[1].gameObject.SetActive(!flow.InCup); MenuItem.ChainRow(flow.InCup ? Items.FindAll(static x => x.Label != "もう一度") : Items); }
        (title.text, note.text) = (result.Title, result.Note);
        var alone = result.Rows.Count == 1;
        place.text = alone ? "" : result.Place.ToString();
        suffix.text = alone ? result.NewRecord ? "新記録！" : "完走" : cup && result.Place == 1 ? "位　優勝！" : "位";
        suffix.rectTransform.anchoredPosition = new(alone ? 0 : 104, -108);
        winner.texture = art.riders[result.Winner];
        UiKit.Clear(list);
        for (var i = 0; i < result.Rows.Count; i++)
        {
            var x = result.Rows[i];
            var row = UiKit.Rect(list, "Row", new(0.5f, 1), new(0, -i * 88), new(1040, 80));
            var plate = row.Key();
            plate.raycastTarget = false;
            plate.Light(x.Local);
            var (color, sub) = x.Local ? (Color.white, UiKit.Pale) : (UiKit.Paper, UiKit.Dim);
            UiKit.Text(row, x.Place.ToString(), new(0, 0.5f), new(16, 0), new(70, 70), 50, x.Local ? Color.white : UiKit.Cyan, TextAlignmentOptions.Center).With(Fonts.Latin);
            UiArt.Put(row, art.faces[x.Rider], new(0, 0.5f), new(98, 0), new(74, 74));
            UiKit.Text(row, x.Name, new(0, 0.5f), new(192, 0), new(300, 70), 31, color);
            UiKit.Text(row, x.Sheep, new(0, 0.5f), new(456, 0), new(250, 70), 22, sub);
            if (x.Time != "") UiKit.Text(row, x.Time, new(1, 0.5f), new(x.Points >= 0 ? -210 : -30, 0), new(200, 70), 38, color, TextAlignmentOptions.Right).With(Fonts.Latin);
            if (x.Points >= 0) UiKit.Text(row, x.Gain > 0 ? $"<size=60%>+{x.Gain}</size>  {x.Points}" : x.Points.ToString(), new(1, 0.5f), new(-30, 0), new(180, 70), 46, color, TextAlignmentOptions.Right).With(Fonts.Latin);
        }
        sound(result.Place <= 3 ? UiSound.Win : UiSound.Lose);
    }
}
