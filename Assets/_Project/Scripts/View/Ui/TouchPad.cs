using R3;
using SheepDerby.Model.Race;
using SheepDerby.ViewModel;
using TMPro;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>スマホの操作。左は触れた所から横にすべらせて曲がり、右はボタンを押す。走るのは自動。</summary>
public sealed class TouchPad
{
    /// <summary>いっぱいに曲がるまでの、指のずれ。</summary>
    const float Reach = 150;
    static readonly Vector2 Home = new(300, 260);

    readonly LocalInput input;
    readonly RectTransform root, ring, knob;
    readonly TextMeshProUGUI big;
    Vector2 origin;
    bool countdown;

    public TouchPad(Transform parent, LocalInput input)
    {
        this.input = input;
        root = UiKit.Fill(parent, "Touch");

        // 曲がる（左半分）。上の端は時計と一時停止のために空ける
        var steer = UiKit.Rect(root, "Steer", default, default, default);
        (steer.anchorMin, steer.anchorMax, steer.offsetMin, steer.offsetMax) = (Vector2.zero, new(0.46f, 0.78f), Vector2.zero, Vector2.zero);
        steer.Paint(Color.clear, raycast: true);
        ring = UiKit.Rect(steer, "Ring", default, Home, Vector2.one * 300);
        ring.pivot = Vector2.one * 0.5f;
        ring.Paint(UiKit.Ink.Alpha(0.30f), Icons.Disc);
        UiKit.Fill(ring, "Line").Paint(UiKit.Cyan.Alpha(0.75f), Icons.Ring);
        UiKit.Text(ring, "←", new(0, 0.5f), new(16, 0), new(60, 60), 44, UiKit.Pale, TextAlignmentOptions.Center);
        UiKit.Text(ring, "→", new(1, 0.5f), new(-16, 0), new(60, 60), 44, UiKit.Pale, TextAlignmentOptions.Center);
        knob = UiKit.Rect(ring, "Knob", new(0.5f, 0.5f), default, Vector2.one * 116);
        knob.Paint(UiKit.Cyan.Alpha(0.70f), Icons.Disc);
        var area = steer.gameObject.AddComponent<TouchArea>();
        area.Pressed = at => { origin = at; ring.anchoredPosition = at; Steer(at); };
        area.Moved = Steer;
        area.Released = () => { ring.anchoredPosition = Home; knob.anchoredPosition = default; input.TouchSteer = 0; };

        // 右手の親指が届く所に、よく使う順に大きく置く
        big = Button("ドリフト", Buttons.Drift, new(-50, 50), 250, 38);
        Button("アイテム", Buttons.Item, new(-70, 330), 200, 32);
        Button("頭突き", Buttons.Ram, new(-330, 50), 200, 34);
        Button("止まる", Buttons.Brake, new(-560, 50), 140, 26);
        Button("後ろ", Buttons.Back, new(-310, 290), 130, 26);

        var pause = UiKit.Rect(root, "Pause", new(0.5f, 1), new(150, -42), new(104, 104));
        pause.Key();
        foreach (var x in (float[])[-14, 14]) UiKit.Rect(pause, "Bar", new(0.5f, 0.5f), new(x, 0), new(12, 44)).Paint(UiKit.Paper);
        pause.gameObject.AddComponent<TouchArea>().Released = input.Pause;
    }

    TextMeshProUGUI Button(string label, Buttons button, Vector2 at, float size, float font)
    {
        var rect = UiKit.Rect(root, label, new(1, 0), at, Vector2.one * size);
        var plate = rect.Key();
        (plate.Corner, plate.Round) = (size / 2, true);
        plate.Light(false);
        var area = rect.gameObject.AddComponent<TouchArea>();
        area.Pressed = _ => { plate.Light(true); input.Touch(button, true); };
        area.Released = () => { plate.Light(false); input.Touch(button, false); };
        return UiKit.Text(rect, label, new(0.5f, 0.5f), default, new(size, size), font, UiKit.Paper, TextAlignmentOptions.Center);
    }

    void Steer(Vector2 at)
    {
        var slide = Mathf.Clamp((at.x - origin.x) / Reach, -1, 1);
        knob.anchoredPosition = new(slide * 92, 0);
        input.TouchSteer = PlayerInput.Slide(slide);
    }

    public bool Visible { set { if (root.gameObject.activeSelf != value) root.gameObject.SetActive(value); } }

    public void Tick(RaceViewModel race)
    {
        var now = race.Session is { State.Phase: RacePhase.Countdown };
        if (now == countdown) return;
        countdown = now;
        big.text = now ? "走る" : "ドリフト"; // 合図の前だけ、ロケットスタートを狙うボタンになる
    }
}
