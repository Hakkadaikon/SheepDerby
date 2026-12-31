using System;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>中央に開くガラス板。上に絵記号と題、右上に閉じるボタンの絵、下に説明欄を持つ。</summary>
public abstract class BoardPanel : MenuScreen
{
    protected const float HeadHeight = 104, Margin = 40;

    protected readonly RectTransform Board;

    protected BoardPanel(Transform parent, string title, string english, Icon icon, Vector2 size, Action<UiSound> sound) : base(parent, title, sound)
    {
        UiKit.Fill(Root, "Dim").Paint(new(0, 0.03f, 0.05f, 0.45f), raycast: true);
        Board = Enter(UiKit.Panel(Root, "Board", new(0.5f, 0.5f), default, size, raycast: true), new(0, -60));
        var badge = UiKit.Rect(Board, "Badge", new(0, 1), new(Margin, -20), new(66, 66));
        badge.Paint(UiKit.Cyan.Alpha(0.12f), Icons.Disc);
        UiKit.Fill(badge, "Ring").Paint(UiKit.Cyan, Icons.Ring);
        UiKit.Symbol(badge, icon, new(0.5f, 0.5f), default, 40, UiKit.Pale);
        UiKit.Text(Board, title, new(0, 1), new(Margin + 88, -18), new(600, 70), 42, UiKit.Paper);
        UiKit.Text(Board, english, new(1, 1), new(-Margin, -20), new(500, 66), 30, UiKit.Cyan.Alpha(0.75f), TMPro.TextAlignmentOptions.Right).With(Fonts.Latin).characterSpacing = 6;
        UiKit.Rule(Board, new(0.5f, 1), new(0, -HeadHeight), size.x - 48);
        Help = UiKit.Text(Board, "", new(0, 0), new(Margin, 18), new(size.x - Margin * 2, 34), 22, UiKit.Dim);
    }

    /// <summary>板の中の見出し。</summary>
    protected static void Section(Transform parent, string text, Vector2 at, float width)
    {
        UiKit.Text(parent, text, new(0, 1), at, new(width, 34), 25, UiKit.Cyan);
        UiKit.Rule(parent, new(0, 1), new(at.x, at.y - 38), width);
    }
}
