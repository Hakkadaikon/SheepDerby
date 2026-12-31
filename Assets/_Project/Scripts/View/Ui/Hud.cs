using System;
using ObservableCollections;
using R3;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Race;
using SheepDerby.ViewModel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>レース中の画面。</summary>
public sealed class Hud
{
    readonly RaceViewModel race;
    readonly UiArt art;
    readonly RectTransform root, itemBox, stamina, banner, dog, standings;
    readonly CanvasGroup group;
    readonly RawImage item;
    readonly TextMeshProUGUI rank, suffix, lap, time, kmh, itemName, uses, bannerText, note, wrong, hint;
    readonly Shape staminaShape, ramTag;
    readonly CourseMap map;
    readonly Image[] dots = new Image[8];
    readonly (RectTransform Rect, Shape Back, RawImage Face, TextMeshProUGUI Name)[] rows = new (RectTransform, Shape, RawImage, TextMeshProUGUI)[8];
    float bannerAge = 9, rankAge = 9, itemAge = 9;

    public Hud(Transform parent, UiArt art, RaceViewModel race, LocalInput input, BalanceFiles balance)
    {
        (this.race, this.art) = (race, art);
        root = UiKit.Fill(parent, "Hud");
        group = root.gameObject.AddComponent<CanvasGroup>();
        (group.interactable, group.blocksRaycasts) = (false, false);

        // ---- 順位（左下） ----
        var place = UiKit.Rect(root, "Rank", new(0, 0), new(54, 30), new(420, 260)).Tilt(4);
        rank = UiKit.Text(place, "1", new(0, 0), new(0, -14), new(260, 260), 260, Color.white).With(Fonts.Latin).Outlined(0.18f);
        suffix = UiKit.Text(place, "/8", new(0, 0), new(128, 14), new(220, 90), 80, Color.white).With(Fonts.Latin).Outlined(0.2f);

        // ---- 周と時間（右上） ----
        var top = UiKit.Slab(root, "Top", new(1, 1), new(46, -30), new(440, 128), UiKit.Shade);
        UiKit.Text(top, "LAP", new(0, 1), new(40, -12), new(100, 50), 40, UiKit.Yellow).With(Fonts.Latin);
        lap = UiKit.Text(top, "", new(0, 1), new(112, -4), new(240, 60), 60, Color.white).With(Fonts.Latin);
        time = UiKit.Text(top, "", new(0, 0), new(24, 8), new(340, 56), 50, Color.white).With(Fonts.Latin);

        // ---- アイテム（上の真ん中） ----
        itemBox = UiKit.Rect(root, "Item", new(0.5f, 1), new(0, -26), new(148, 148));
        itemBox.Shape(UiKit.Shade).Lean = 0.08f;
        item = UiArt.Put(itemBox, null, new(0.5f, 0.5f), default, new(130, 130));
        uses = UiKit.Text(itemBox, "", new(1, 0), new(4, -10), new(90, 60), 54, UiKit.Yellow, TextAlignmentOptions.Right).With(Fonts.Latin).Outlined(0.2f);
        itemName = UiKit.Text(itemBox, "", new(0.5f, 0), new(0, -40), new(400, 36), 26, Color.white, TextAlignmentOptions.Center).Outlined();

        // ---- 速さと元気（右下） ----
        var gauge = UiKit.Rect(root, "Gauge", new(1, 0), new(-54, 34), new(420, 130));
        kmh = UiKit.Text(gauge, "0", new(1, 0), new(-74, 34), new(300, 100), 96, Color.white, TextAlignmentOptions.Right).With(Fonts.Latin).Outlined(0.18f);
        UiKit.Text(gauge, "km/h", new(1, 0), new(0, 46), new(80, 40), 32, Color.white, TextAlignmentOptions.Left).With(Fonts.Latin).Outlined(0.2f);
        UiKit.Slab(gauge, "Back", new(1, 0), new(0, 0), new(400, 30), UiKit.Shade);
        stamina = UiKit.Slab(gauge, "Fill", new(1, 0), new(-5, 5), new(390, 20), UiKit.Yellow);
        (stamina.pivot, stamina.anchoredPosition) = (new(0, 0), new(-395, 5));
        staminaShape = stamina.GetComponent<Shape>();
        var ram = UiKit.Slab(gauge, "Ram", new(1, 0), new(-330, 36), new(110, 32), UiKit.Red);
        ramTag = ram.GetComponent<Shape>();
        UiKit.Text(ram, "頭突き", new(0.5f, 0.5f), default, new(110, 32), 22, Color.white, TextAlignmentOptions.Center);

        // ---- 地図 ----
        var holder = UiKit.Rect(root, "Map", new(1, 0.5f), new(-44, 20), new(290, 290));
        map = UiKit.Fill(holder, "Line").gameObject.AddComponent<CourseMap>();
        for (var i = 0; i < dots.Length; i++)
        {
            var dot = UiKit.Rect(holder, "Dot", new(0.5f, 0.5f), default, Vector2.one * 20);
            dots[i] = dot.Paint(UiKit.Ink, UiKit.Circle);
            UiKit.Fill(dot, "In", 3).Paint(Color.white, UiKit.Circle);
        }

        // ---- 順位表（左） ----
        standings = UiKit.Rect(root, "Standings", new(0, 1), new(40, -36), new(280, 520));
        for (var i = 0; i < rows.Length; i++)
        {
            var row = UiKit.Slab(standings, "Row", new(0, 1), new(-i * 60 * UiKit.Lean + 60, -i * 60), new(250, 54), UiKit.Shade);
            UiKit.Text(row, (i + 1).ToString(), new(0, 0.5f), new(12, 0), new(30, 50), 36, Color.white, TextAlignmentOptions.Center).With(Fonts.Latin);
            rows[i] = (row, row.GetComponent<Shape>(), UiArt.Put(row, art.faces[0], new(0, 0.5f), new(44, 0), new(52, 52)), UiKit.Text(row, "", new(0, 0.5f), new(102, 0), new(134, 50), 20, Color.white));
            rows[i].Name.enableAutoSizing = true;
            (rows[i].Name.fontSizeMin, rows[i].Name.fontSizeMax) = (12, 21);
        }

        // ---- 真ん中の知らせ ----
        banner = UiKit.Rect(root, "Banner", new(0.5f, 0.5f), new(0, 262), new(1400, 260)).Tilt(4);
        bannerText = UiKit.Text(banner, "", new(0.5f, 0.5f), default, new(1400, 260), 170, UiKit.Yellow, TextAlignmentOptions.Center).With(Fonts.Heading).Outlined();
        note = UiKit.Text(root, "", new(0.5f, 0.5f), new(0, 150), new(1200, 70), 46, Color.white, TextAlignmentOptions.Center).With(Fonts.Heading).Outlined();
        wrong = UiKit.Text(root, "逆走しています！", new(0.5f, 0.5f), new(0, 220), new(1200, 100), 76, UiKit.Red, TextAlignmentOptions.Center).With(Fonts.Heading).Outlined();
        dog = UiKit.Slab(root, "Dog", new(0.5f, 0), new(0, 150), new(440, 92), UiKit.Red);
        UiArt.Put(dog, art[ItemId.Dog], new(0, 0.5f), new(24, 8), new(104, 104));
        UiKit.Text(dog, "牧羊犬が来る！", new(0, 0.5f), new(136, 0), new(300, 80), 34, Color.white);
        hint = UiKit.Text(root, "", new(0.5f, 0), new(0, 60), new(1400, 40), 27, Color.white, TextAlignmentOptions.Center).Outlined();

        // ---- 値とつなぐ ----
        race.Rank.Subscribe(this, static (x, h) => { h.rank.text = x.ToString(); h.rank.color = x switch { 1 => UiKit.Yellow, 2 => UiKit.Hex(0xE4EAEE), 3 => UiKit.Hex(0xE8A065), _ => Color.white }; h.rankAge = 0; }).AddTo(root);
        race.Racers.Subscribe(this, static (x, h) => { h.suffix.text = "/" + x; h.rank.transform.parent.gameObject.SetActive(x > 1); h.standings.gameObject.SetActive(x > 1); }).AddTo(root);
        race.Lap.Subscribe(lap, static (x, t) => t.text = x).AddTo(root);
        race.Time.Subscribe(time, static (x, t) => t.text = x == 0 ? "0:00.00" : Format.Time(x)).AddTo(root);
        race.Kmh.Subscribe(kmh, static (x, t) => t.SetText("{0}", x)).AddTo(root);
        race.Stamina.Subscribe(stamina, static (x, r) => r.sizeDelta = new(390 * Mathf.Clamp01(x), 20)).AddTo(root);
        race.CanRam.Subscribe(this, static (x, h) => { h.ramTag.color = x ? UiKit.Red : new(0.3f, 0.3f, 0.3f, 0.7f); h.staminaShape.color = x ? UiKit.Yellow : UiKit.Gray; }).AddTo(root);
        race.Item.CombineLatest(race.Uses, race.Rolling, static (i, n, r) => (i, n, r)).Subscribe((this, balance), static (x, o) => o.Item1.ShowItem(x.i, x.n, x.r, o.balance)).AddTo(root);
        race.Banner.Subscribe(this, static (x, h) => { h.bannerText.text = x; h.bannerText.fontSize = x.Length <= 1 ? 260 : 150; h.bannerAge = 0; }).AddTo(root);
        race.Note.Subscribe(note, static (x, t) => t.text = x).AddTo(root);
        race.WrongWay.Subscribe(wrong.gameObject, static (x, g) => g.SetActive(x)).AddTo(root);
        race.DogAlert.Subscribe(dog.gameObject, static (x, g) => g.SetActive(x)).AddTo(root);
        input.IsGamepad.Subscribe(this, static (x, h) => h.hint.text = x ? "A 走る　RB ドリフト　X 頭突き　Y アイテム" : "W 走る　A D 曲がる　Space ドリフト　J 頭突き　K アイテム").AddTo(root);
        race.Standings.ObserveReplace().Subscribe(this, static (x, h) => h.ShowRow(x.Index, x.NewValue)).AddTo(root);
        race.Standings.ObserveCountChanged().Subscribe(this, static (n, h) => { for (var i = 0; i < h.rows.Length; i++) h.rows[i].Rect.gameObject.SetActive(i < n); }).AddTo(root);
    }

    public bool Visible { set { if (root.gameObject.activeSelf != value) root.gameObject.SetActive(value); } }

    void ShowRow(int i, Standing x)
    {
        rows[i].Back.color = x.Local ? new(0.82f, 0.55f, 0.05f, 0.94f) : UiKit.Shade;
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
        var now = Time.unscaledTime;
        bannerAge += dt; rankAge += dt; itemAge += dt;
        banner.localScale = Vector3.one * (1 + Mathf.Pow(Mathf.Clamp01(1 - bannerAge / 0.18f), 2) * 0.9f);
        rank.rectTransform.localScale = Vector3.one * (1 + Mathf.Clamp01(1 - rankAge / 0.25f) * 0.28f);
        itemBox.localScale = Vector3.one * (1 + Mathf.Clamp01(1 - itemAge / 0.2f) * 0.25f);
        if (race.Rolling.Value) item.texture = art.items[1 + (int)(now * 14) % (art.items.Length - 1)];
        dog.localScale = Vector3.one * (1 + Mathf.Abs(Mathf.Sin(now * 9)) * 0.08f);
        wrong.alpha = Mathf.Sin(now * 9) > -0.3f ? 1 : 0;
        // 操作の案内は、走り始めてしばらくで消す
        hint.alpha = Mathf.Clamp01(1 - (session.State.RaceTick / 60f - 8));

        map.Course = session.Simulation.Course;
        for (var i = 0; i < dots.Length; i++)
        {
            var on = i < driver.Racers.Count;
            if (dots[i].gameObject.activeSelf != on) dots[i].gameObject.SetActive(on);
            if (!on) continue;
            var mine = i == session.LocalPlayer;
            var at = map.Point(driver.Racers[i].Position);
            dots[i].rectTransform.anchoredPosition = at;
            dots[i].rectTransform.sizeDelta = Vector2.one * (mine ? 30 : 20);
            dots[i].transform.GetChild(0).GetComponent<Image>().color = mine ? UiKit.Yellow : session.State.Racers[i].Rank == 1 ? UiKit.Red : Color.white;
        }
        if (dots[session.LocalPlayer].transform.GetSiblingIndex() != dots[0].transform.parent.childCount - 1) dots[session.LocalPlayer].transform.SetAsLastSibling();
    }
}
