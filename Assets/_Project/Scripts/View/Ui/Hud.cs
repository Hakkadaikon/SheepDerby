using System;
using ObservableCollections;
using R3;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Race;
using SheepDerby.ViewModel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>レース中の画面。左上に時間と周、右上に順位、左下に地図、右下に走りの状態を置く。</summary>
public sealed class Hud
{
    readonly RaceViewModel race;
    readonly UiArt art;
    readonly RectTransform root, itemBox, banner, dog, standings, position;
    readonly CanvasGroup group, hint;
    readonly RawImage item;
    readonly TextMeshProUGUI course, rank, gap, lap, time, kmh, energy, itemName, uses, bannerText, note, wrong;
    readonly Bar lapBar, speedBar, energyBar;
    readonly Glass ram;
    readonly TextMeshProUGUI ramText;
    readonly RectTransform[] hints = new RectTransform[2];
    readonly CourseMap map;
    readonly Image[] dots = new Image[Roster.All.Length];
    readonly (RectTransform Rect, Glass Back, RawImage Face, TextMeshProUGUI Name)[] rows = new (RectTransform, Glass, RawImage, TextMeshProUGUI)[Roster.All.Length];
    float bannerAge = 9, rankAge = 9, itemAge = 9;

    public Hud(Transform parent, UiArt art, RaceViewModel race, LocalInput input, BalanceFiles balance)
    {
        (this.race, this.art) = (race, art);
        root = UiKit.Fill(parent, "Hud");
        group = root.gameObject.AddComponent<CanvasGroup>();
        (group.interactable, group.blocksRaycasts) = (false, false);

        // 明るい空の上でも読めるよう、両端の文字の後ろだけを沈める
        foreach (var side in (ReadOnlySpan<float>)[0, 1])
        {
            var shade = UiKit.Rect(root, "Shade", new(side, 1), default, new(460, 1080));
            shade.localScale = new(side == 0 ? 1 : -1, 1, 1);
            shade.pivot = new(0, 1);
            shade.anchoredPosition = default;
            shade.Paint(UiKit.Ink.Alpha(0.42f), Icons.Fade);
        }

        // ---- 時間と周（左上） ----
        var clock = UiKit.Rect(root, "Clock", new(0, 1), new(44, -32), new(400, 180));
        UiKit.Text(clock, "TIME", new(0, 1), new(0, 0), new(200, 36), 30, UiKit.Cyan).With(Fonts.Latin).Outlined();
        time = UiKit.Text(clock, "", new(0, 1), new(-2, -30), new(400, 74), 70, UiKit.Paper).With(Fonts.Latin).Outlined(0.12f);
        lap = UiKit.Text(clock, "", new(0, 1), new(0, -106), new(300, 40), 34, UiKit.Cyan).With(Fonts.Latin).Outlined();
        lapBar = UiKit.Bar(clock, new(0, 1), new(0, -148), new(250, 13), UiKit.Cyan);

        // ---- 順位（右上） ----
        position = UiKit.Rect(root, "Position", new(1, 1), new(-44, -32), new(400, 180));
        UiKit.Text(position, "POSITION", new(1, 1), default, new(300, 36), 30, UiKit.Cyan, TextAlignmentOptions.Right).With(Fonts.Latin).Outlined();
        rank = UiKit.Text(position, "", new(1, 1), new(0, -28), new(400, 96), 98, UiKit.Cyan, TextAlignmentOptions.Right).With(Fonts.Latin).Outlined(0.1f);
        rank.rectTransform.pivot = new(1, 1);
        gap = UiKit.Text(position, "", new(1, 1), new(0, -124), new(400, 38), 26, UiKit.Paper, TextAlignmentOptions.Right).Outlined();

        // ---- 順位表（右） ----
        standings = UiKit.Rect(root, "Standings", new(1, 1), new(-44, -208), new(250, 480));
        for (var i = 0; i < rows.Length; i++)
        {
            var row = UiKit.Plate(standings, "Row", new(1, 1), new(0, -i * 50), new(236, 45), 7);
            UiKit.Text(row, (i + 1).ToString(), new(0, 0.5f), new(6, 0), new(30, 45), 28, UiKit.Cyan, TextAlignmentOptions.Center).With(Fonts.Latin);
            rows[i] = (row, row.GetComponent<Glass>(), UiArt.Put(row, art.faces[0], new(0, 0.5f), new(38, 0), new(43, 43)), UiKit.Text(row, "", new(0, 0.5f), new(90, 0), new(138, 45), 19, UiKit.Paper));
            rows[i].Name.enableAutoSizing = true;
            (rows[i].Name.fontSizeMin, rows[i].Name.fontSizeMax) = (12, 20);
        }

        // ---- アイテム（上の真ん中） ----
        itemBox = UiKit.Plate(root, "Item", new(0.5f, 1), new(0, -30), new(136, 136), 18);
        itemBox.GetComponent<Glass>().Bracket = 20;
        item = UiArt.Put(itemBox, null, new(0.5f, 0.5f), default, new(118, 118));
        uses = UiKit.Text(itemBox, "", new(1, 0), new(-8, 0), new(90, 50), 40, UiKit.Cyan, TextAlignmentOptions.Right).With(Fonts.Latin).Outlined();
        itemName = UiKit.Text(itemBox, "", new(0.5f, 0), new(0, -42), new(400, 36), 24, UiKit.Paper, TextAlignmentOptions.Center).Outlined();

        // ---- 走りの状態（右下） ----
        var data = UiKit.Plate(root, "Data", new(1, 0), new(-44, 96), new(390, 190), 18);
        data.GetComponent<Glass>().Bracket = 26;
        UiKit.Text(data, "速さ", new(0, 1), new(24, -16), new(200, 40), 23, UiKit.Pale);
        UiKit.Text(data, "km/h", new(1, 1), new(-24, -24), new(100, 32), 24, UiKit.Dim, TextAlignmentOptions.Right).With(Fonts.Latin);
        kmh = UiKit.Text(data, "0", new(1, 1), new(-80, -8), new(200, 54), 52, UiKit.Paper, TextAlignmentOptions.Right).With(Fonts.Latin);
        speedBar = UiKit.Bar(data, new(0.5f, 1), new(0, -66), new(342, 13), UiKit.Cyan);
        UiKit.Text(data, "元気", new(0, 1), new(24, -94), new(200, 36), 23, UiKit.Pale);
        energy = UiKit.Text(data, "", new(1, 1), new(-24, -94), new(200, 36), 32, UiKit.Paper, TextAlignmentOptions.Right).With(Fonts.Latin);
        var tag = UiKit.Rect(data, "Ram", new(0, 1), new(92, -96), new(104, 32));
        ram = tag.Key();
        (ram.Corner, ram.raycastTarget) = (5, false);
        ramText = UiKit.Text(tag, "頭突き", new(0.5f, 0.5f), default, new(104, 32), 19, UiKit.Paper, TextAlignmentOptions.Center);
        energyBar = UiKit.Bar(data, new(0.5f, 1), new(0, -138), new(342, 13), UiKit.Cyan);

        // ---- 操作の案内（下） ----
        hint = UiKit.Rect(root, "Hint", new(1, 0), new(-44, 34), new(900, 40)).gameObject.AddComponent<CanvasGroup>();
        for (var pad = 0; pad < hints.Length; pad++)
        {
            hints[pad] = UiKit.Rect(hint.transform, "Keys", new(1, 0.5f), default, new(900, 40));
            var x = 0f;
            foreach (var (key, word) in pad == 0
                ? (ReadOnlySpan<(string, string)>)[("W", "走る"), ("A D", "曲がる"), ("SPACE", "ドリフト"), ("J", "頭突き"), ("K", "アイテム")]
                : [("A", "走る"), ("RB", "ドリフト"), ("X", "頭突き"), ("Y", "アイテム")])
            {
                x += UiKit.KeyCap(hints[pad], key, new(0, 0.5f), new(x, 0)) + 10;
                UiKit.Text(hints[pad], word, new(0, 0.5f), new(x, 0), new(200, 40), 23, UiKit.Paper).Outlined();
                x += UiKit.Measure(Fonts.Main, word, 23) + 26;
            }
            hints[pad].sizeDelta = new(x - 26, 40);
        }

        // ---- 地図（左下） ----
        var disc = UiKit.Rect(root, "Map", new(0, 0), new(44, 88), new(262, 262));
        disc.Paint(new(0.012f, 0.08f, 0.11f, 0.62f), Icons.Disc);
        UiKit.Fill(disc, "Glow", -5).Paint(UiKit.Cyan.Alpha(0.25f), Icons.Ring);
        UiKit.Fill(disc, "Ring").Paint(UiKit.Cyan, Icons.Ring);
        course = UiKit.Text(root, "", new(0, 0), new(44, 36), new(500, 40), 27, UiKit.Cyan).Outlined();
        var holder = UiKit.Rect(disc, "Course", new(0.5f, 0.5f), default, new(196, 196));
        map = UiKit.Fill(holder, "Line").gameObject.AddComponent<CourseMap>();
        for (var i = 0; i < dots.Length; i++)
        {
            var dot = UiKit.Rect(holder, "Dot", new(0.5f, 0.5f), default, Vector2.one * 16);
            dots[i] = dot.Paint(UiKit.Ink, Icons.Disc);
            UiKit.Fill(dot, "In", 2.5f).Paint(UiKit.Paper, Icons.Disc);
        }

        // ---- 真ん中の知らせ ----
        banner = UiKit.Rect(root, "Banner", new(0.5f, 0.5f), new(0, 236), new(1400, 260));
        bannerText = UiKit.Text(banner, "", new(0.5f, 0.5f), default, new(1400, 260), 110, UiKit.Pale, TextAlignmentOptions.Center).Outlined();
        note = UiKit.Text(root, "", new(0.5f, 0.5f), new(0, 140), new(1200, 70), 38, UiKit.Paper, TextAlignmentOptions.Center).Outlined();
        wrong = UiKit.Text(root, "逆走しています！", new(0.5f, 0.5f), new(0, 220), new(1200, 100), 64, UiKit.Red, TextAlignmentOptions.Center).Outlined();
        dog = UiKit.Plate(root, "Dog", new(0.5f, 0), new(0, 130), new(400, 88), 16);
        dog.GetComponent<Glass>().Tint(new(0.45f, 0.08f, 0.06f, 0.85f), new(0.25f, 0.03f, 0.03f, 0.9f), UiKit.Red, 20);
        UiArt.Put(dog, art[ItemId.Dog], new(0, 0.5f), new(18, 4), new(88, 88));
        UiKit.Text(dog, "牧羊犬が来る！", new(0, 0.5f), new(118, 0), new(270, 80), 31, UiKit.Paper);

        // ---- 値とつなぐ ----
        race.Rank.CombineLatest(race.Racers, static (r, n) => (r, n)).Subscribe(this, static (x, h) =>
        {
            h.rank.SetText("{0}<size=70%>/{1}</size>", x.r, x.n);
            h.rankAge = 0;
            h.position.gameObject.SetActive(x.n > 1);
            h.standings.gameObject.SetActive(x.n > 1);
        }).AddTo(root);
        race.Gap.CombineLatest(race.Rank, static (g, r) => (g, r)).Subscribe(gap, static (x, t) => t.SetText(x.r == 1 ? "後ろと {0:1} m" : "前と {0:1} m", x.g)).AddTo(root);
        race.Lap.Subscribe(lap, static (x, t) => t.text = "LAP " + x).AddTo(root);
        race.LapProgress.Subscribe(lapBar, static (x, b) => b.Set(x)).AddTo(root);
        race.Time.Subscribe(time, static (x, t) => t.text = x == 0 ? "0:00.00" : Format.Time(x)).AddTo(root);
        race.Kmh.Subscribe(this, static (x, h) => { h.kmh.SetText("{0}", x); h.speedBar.Set(x / FullKmh); }).AddTo(root);
        race.Stamina.Subscribe(this, static (x, h) => { h.energyBar.Set(x); h.energy.SetText("{0}%", Mathf.RoundToInt(Mathf.Clamp01(x) * 100)); }).AddTo(root);
        race.CanRam.Subscribe(this, static (x, h) => { h.ram.Light(x); h.ramText.color = x ? Color.white : UiKit.Dim; h.energyBar.Tint(x ? UiKit.Cyan : UiKit.Dim); }).AddTo(root);
        race.Item.CombineLatest(race.Uses, race.Rolling, static (i, n, r) => (i, n, r)).Subscribe((this, balance), static (x, o) => o.Item1.ShowItem(x.i, x.n, x.r, o.balance)).AddTo(root);
        race.Banner.Subscribe(this, static (x, h) => { h.bannerText.text = x; h.bannerText.fontSize = x.Length <= 1 ? 210 : 110; h.bannerAge = 0; }).AddTo(root);
        race.Note.Subscribe(note, static (x, t) => t.text = x).AddTo(root);
        race.WrongWay.Subscribe(wrong.gameObject, static (x, g) => g.SetActive(x)).AddTo(root);
        race.DogAlert.Subscribe(dog.gameObject, static (x, g) => g.SetActive(x)).AddTo(root);
        input.IsGamepad.CombineLatest(input.IsTouch, static (pad, touch) => (pad, touch)).Subscribe((h: this, data, disc), static (x, o) =>
        {
            o.h.hints[0].gameObject.SetActive(!x.pad && !x.touch);
            o.h.hints[1].gameObject.SetActive(x.pad);
            o.h.course.gameObject.SetActive(!x.touch);
            // 画面のボタンで遊ぶときは、両手の親指の下を空ける
            Place(o.data, new(x.touch ? 0.5f : 1, 0), x.touch ? new(0, 24) : new(-44, 96), x.touch ? 0.8f : 1);
            Place(o.disc, new(0, x.touch ? 1 : 0), x.touch ? new(44, -214) : new(44, 88), x.touch ? 0.8f : 1);
            o.h.dog.anchoredPosition = new(0, x.touch ? 200 : 130);
        }).AddTo(root);
        race.Standings.ObserveReplace().Subscribe(this, static (x, h) => h.ShowRow(x.Index, x.NewValue)).AddTo(root);
        race.Standings.ObserveCountChanged().Subscribe(this, static (n, h) => { for (var i = 0; i < h.rows.Length; i++) h.rows[i].Rect.gameObject.SetActive(i < n); }).AddTo(root);
    }

    /// <summary>速さの棒がいっぱいになる値。加速したときの最高に近い。</summary>
    const float FullKmh = 280;

    static void Place(RectTransform r, Vector2 corner, Vector2 at, float scale)
    {
        r.anchorMin = r.anchorMax = r.pivot = corner;
        (r.anchoredPosition, r.localScale) = (at, Vector3.one * scale);
    }

    public bool Visible { set { if (root.gameObject.activeSelf != value) root.gameObject.SetActive(value); } }

    void ShowRow(int i, Standing x)
    {
        rows[i].Back.Light(x.Local);
        rows[i].Face.texture = art.faces[x.Rider];
        rows[i].Name.text = race.Name(x.Racer);
    }

    void ShowItem(ItemId id, int n, bool rolling, BalanceFiles balance)
    {
        item.enabled = id is not ItemId.None || rolling;
        if (id is not ItemId.None) { item.texture = art[id]; itemAge = 0; }
        itemName.text = id is ItemId.None ? "" : balance.Balance[id].Label;
        uses.text = n > 1 ? "×" + n : "";
    }

    public void Tick(RaceDriver driver, float dt)
    {
        if (!root.gameObject.activeSelf || race.Session is not { } session) return;
        var now = FrameClock.Now;
        bannerAge += dt; rankAge += dt; itemAge += dt;
        banner.localScale = Vector3.one * (1 + Mathf.Pow(Mathf.Clamp01(1 - bannerAge / 0.18f), 2) * 0.9f);
        rank.rectTransform.localScale = Vector3.one * (1 + Mathf.Clamp01(1 - rankAge / 0.25f) * 0.28f);
        itemBox.localScale = Vector3.one * (1 + Mathf.Clamp01(1 - itemAge / 0.2f) * 0.25f);
        if (race.Rolling.Value) item.texture = art.items[1 + (int)(now * 14) % (art.items.Length - 1)];
        dog.localScale = Vector3.one * (1 + Mathf.Abs(Mathf.Sin(now * 9)) * 0.08f);
        wrong.alpha = Mathf.Sin(now * 9) > -0.3f ? 1 : 0;
        // 操作の案内は、走り始めてしばらくで消す
        hint.alpha = Mathf.Clamp01(1 - (session.State.RaceTick / 60f - 8));

        if (map.Course != session.Simulation.Course) (map.Course, course.text) = (session.Simulation.Course, session.Simulation.Course.Name);
        for (var i = 0; i < dots.Length; i++)
        {
            var on = i < driver.Racers.Count;
            if (dots[i].gameObject.activeSelf != on) dots[i].gameObject.SetActive(on);
            if (!on) continue;
            var mine = i == session.LocalPlayer;
            var at = map.Point(driver.Racers[i].Position);
            dots[i].rectTransform.anchoredPosition = at;
            dots[i].rectTransform.sizeDelta = Vector2.one * (mine ? 24 : 15);
            dots[i].transform.GetChild(0).GetComponent<Image>().color = mine ? UiKit.Cyan : UiKit.Paper;
        }
        if (dots[session.LocalPlayer].transform.GetSiblingIndex() != dots[0].transform.parent.childCount - 1) dots[session.LocalPlayer].transform.SetAsLastSibling();
    }
}
