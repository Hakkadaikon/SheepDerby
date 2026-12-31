using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>中央に開く面。画面の上下を貫く深緑の斜めの面に、大きな英字の題と説明欄を持つ。</summary>
public abstract class BoardPanel : MenuScreen
{
    protected readonly RectTransform Board;
    readonly Vector2 size;
    readonly RectTransform tag;
    readonly TextMeshProUGUI name, label;

    protected BoardPanel(Transform parent, string title, string english, Vector2 size, Color accent, Action<UiSound> sound) : base(parent, title, sound)
    {
        this.size = size;
        UiKit.Fill(Root, "Dim").Paint(new(0, 0, 0, 0.5f), raycast: true);
        const float tall = 1500;
        Enter(UiKit.Slab(Root, "Accent", new(0.5f, 0.5f), new(-34, 0), new(size.x + 170, tall), accent), new(-900, 0));
        var side = Enter(UiKit.Slab(Root, "Side", new(0.5f, 0.5f), default, new(size.x + 80, tall), UiKit.Ink), new(900, 0));
        side.gameObject.AddComponent<Mask>(); // 歯車を深緑の面の中だけに見せる
        Enter(UiKit.Slab(Root, "Line", new(0.5f, 0.5f), new(size.x * 0.5f + 64, 0), new(7, tall), Color.white), new(500, 0));
        Emblem(side, new(0.5f, 0.5f), new(size.x * -0.5f + 130, -330), 640, UiKit.Hex(0x1A2E26));

        Board = UiKit.Rect(Root, "Board", new(0.5f, 0.5f), default, size);
        var head = Enter(UiKit.Rect(Board, "Head", new(0, 1), At(0, 34), new(900, 150)).Tilt(3), new(-300, 0));
        name = UiKit.Text(head, UiKit.Caps(english), new(0, 1), default, new(900, 140), 150, Color.white).With(Fonts.Latin);
        tag = UiKit.Slab(head, "Tag", new(0, 1), new(0, -76), new(100, 42), accent);
        label = UiKit.Text(tag, title, new(0.5f, 0.5f), default, new(400, 42), 27, accent == UiKit.Yellow ? UiKit.Ink : Color.white, TextAlignmentOptions.Center);
        Help = UiKit.Text(Board, "", new(0, 0), new(48 + UiKit.Along(46 - size.y, size.y), 26), new(size.x - 96, 40), 25, UiKit.Yellow);
    }

    protected override void Arrange()
    {
        tag.anchoredPosition = new(name.preferredWidth + 34, -76);
        tag.sizeDelta = new(label.preferredWidth + 44, 42);
    }

    /// <summary>板の左上から測った位置を、斜めの線に沿わせる。</summary>
    protected Vector2 At(float x, float y) => new(x + UiKit.Along(y, size.y), y);
    protected override Vector2 Place(Vector2 at, Vector2 size) => at + new Vector2(UiKit.Along(at.y - size.y * 0.5f, this.size.y), 0);
}
