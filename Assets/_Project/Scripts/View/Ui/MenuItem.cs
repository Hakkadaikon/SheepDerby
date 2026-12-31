using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>メニューの1つ。決定するボタンと、左右で値を変える行の両方に使う。</summary>
public sealed class MenuItem : Selectable, ISubmitHandler, ICancelHandler, IPointerClickHandler, IDragHandler
{
    Glass plate;
    TextMeshProUGUI label, value;
    Image symbol;
    Action submit, cancel;
    Action<UiSound> sound;
    Choice choice;
    /// <summary>値を選ぶ部分。押した位置から段階を求める。</summary>
    RectTransform control, knob;
    Bar bar;
    (Glass Plate, TextMeshProUGUI Text)[] cells = [];

    public string Help { get; private set; }
    public string Label { get; private set; }
    /// <summary>選ばれている間に毎回呼ばれる。説明文の表示に使う。</summary>
    public Action<MenuItem> Selected { get; set; }

    static MenuItem Make(Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size, string help, Action<UiSound> sound, Action cancel, Action submit)
    {
        var rect = UiKit.Rect(parent, text, anchor, position, size);
        var plate = rect.Key();
        var item = rect.gameObject.AddComponent<MenuItem>();
        (item.transition, item.targetGraphic, item.plate) = (Transition.None, plate, plate);
        (item.Help, item.Label, item.sound, item.cancel, item.submit) = (help, text, sound, cancel, submit);
        return item;
    }

    /// <summary>決定するボタン。絵記号か顔があれば左に置き、文字も左に寄せる。</summary>
    public static MenuItem Button(Transform parent, string text, Icon? icon, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, string help, Action<UiSound> sound, Action cancel, Action submit, Texture2D face = null)
    {
        var item = Make(parent, text, anchor, position, size, help, sound, cancel, submit);
        if (icon is { } x) item.symbol = UiKit.Symbol(item.transform, x, new(0, 0.5f), new(size.y * 0.28f, 0), size.y * 0.52f, UiKit.Dim);
        if (face != null) UiArt.Put(item.transform, face, new(0, 0.5f), new(8, 0), Vector2.one * (size.y - 6));
        var left = icon is null && face == null ? 0 : size.y * 1.1f;
        item.label = UiKit.Text(item.transform, text, new(0, 0.5f), new(left, 0), new(size.x - left, size.y), fontSize, UiKit.Dim, left == 0 ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);
        item.Highlight(false);
        return item;
    }

    /// <summary>左に名前、右に値を選ぶ部分を置いた行。</summary>
    /// <param name="width">値を選ぶ部分の幅</param>
    public static MenuItem Row(Transform parent, string text, Vector2 position, Vector2 size, float width, float fontSize, string help, Action<UiSound> sound, Action cancel, Choice choice)
    {
        var item = Make(parent, text, new(0, 1), position, size, help, sound, cancel, null);
        item.choice = choice;
        item.label = UiKit.Text(item.transform, text, new(0, 0.5f), new(20, 0), new(size.x - width - 40, size.y), fontSize, UiKit.Paper);
        if (choice.Slider)
        {
            const float number = 76;
            item.value = UiKit.Text(item.transform, "", new(1, 0.5f), new(-20, 0), new(number, size.y), fontSize * 1.1f, UiKit.Paper, TextAlignmentOptions.Right).With(Fonts.Latin);
            item.bar = UiKit.Bar(item.transform, new(1, 0.5f), new(-20 - number, 0), new(width - number, 12), UiKit.Cyan);
            item.control = (RectTransform)item.bar.Rect.parent;
            item.knob = UiKit.Rect(item.control, "Knob", new(0, 0.5f), default, Vector2.one * 24);
            item.knob.pivot = Vector2.one * 0.5f;
            item.knob.Paint(UiKit.Paper, Icons.Disc);
        }
        else
        {
            item.control = UiKit.Rect(item.transform, "Cells", new(1, 0.5f), new(-14, 0), new(width, size.y - 16));
            item.cells = new (Glass, TextMeshProUGUI)[choice.Count];
            var each = width / choice.Count;
            for (var i = 0; i < choice.Count; i++)
            {
                var cell = UiKit.Rect(item.control, "Cell", new(0, 0.5f), new(i * each, 0), new(each - 4, size.y - 16)).Key();
                (cell.Corner, cell.raycastTarget) = (4, false);
                item.cells[i] = (cell, UiKit.Text(cell.transform, choice.Label(i), new(0.5f, 0.5f), default, new(each, size.y - 16), fontSize, UiKit.Dim, TextAlignmentOptions.Center).With(Fonts.Latin));
            }
        }
        item.Refresh();
        item.Highlight(false);
        return item;
    }

    /// <summary>縦に並べ、端で反対側へ回るようにつなぐ。</summary>
    public static void Chain(IReadOnlyList<MenuItem> items)
    {
        for (var i = 0; i < items.Count; i++)
            items[i].navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = items[(i + items.Count - 1) % items.Count], selectOnDown = items[(i + 1) % items.Count] };
    }

    /// <summary>横に並べてつなぐ。</summary>
    public static void ChainRow(IReadOnlyList<MenuItem> items)
    {
        for (var i = 0; i < items.Count; i++)
            items[i].navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = items[(i + items.Count - 1) % items.Count], selectOnRight = items[(i + 1) % items.Count] };
    }

    /// <summary>今の値を絵に反映する。</summary>
    public void Refresh()
    {
        if (choice is null) return;
        var at = Mathf.Clamp(choice.Get(), 0, choice.Count - 1);
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i].Plate.Light(i == at);
            cells[i].Text.color = i == at ? Color.white : UiKit.Dim;
        }
        if (!choice.Slider) return;
        var ratio = at / (choice.Count - 1f);
        bar.Set(ratio);
        knob.anchoredPosition = new(bar.Size.x * ratio, 0);
        value.text = choice.Label(at);
    }

    void Highlight(bool on)
    {
        if (label == null) return;
        if (choice is null) plate.Light(on);
        else plate.Tint(UiKit.Cyan.Alpha(on ? 0.20f : 0), UiKit.Cyan.Alpha(on ? 0.10f : 0), UiKit.Cyan.Alpha(on ? 0.9f : 0), on ? 10 : 0); // 値の行は、値の側の光と競わないよう淡くする
        label.color = on ? Color.white : choice is null ? UiKit.Pale : UiKit.Paper;
        if (symbol != null) symbol.color = label.color;
    }

    public override void OnSelect(BaseEventData e) { base.OnSelect(e); Highlight(true); Selected?.Invoke(this); }
    public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); Highlight(false); }
    public override void OnPointerEnter(PointerEventData e)
    {
        base.OnPointerEnter(e);
        if (IsInteractable() && EventSystem.current.currentSelectedGameObject != gameObject) { EventSystem.current.SetSelectedGameObject(gameObject); sound(UiSound.Move); }
    }

    public override void OnMove(AxisEventData e)
    {
        if (choice is not null && e.moveDir is (MoveDirection.Left or MoveDirection.Right)) { Change(choice.Get() + (e.moveDir is MoveDirection.Left ? -1 : 1)); return; }
        sound(UiSound.Move);
        base.OnMove(e);
    }

    void Change(int step)
    {
        var before = choice.Get();
        choice.Set(step);
        Refresh();
        if (choice.Get() != before) sound(UiSound.Move);
    }

    public void OnSubmit(BaseEventData e)
    {
        if (!IsInteractable()) return;
        if (choice is not null) { Change((choice.Get() + 1) % choice.Count); return; } // 押して何も起きないボタンを作らない
        sound(UiSound.Submit);
        submit();
    }

    public void OnCancel(BaseEventData e) { sound(UiSound.Cancel); cancel?.Invoke(); }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button is not PointerEventData.InputButton.Left || !IsInteractable() || e.dragging) return;
        if (choice is null) OnSubmit(e); else Point(e);
    }

    public void OnDrag(PointerEventData e) { if (choice is { Slider: true } && IsInteractable()) Point(e); }

    /// <summary>押した位置の値にする。値の部分の外では何もしない。</summary>
    void Point(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(control, e.position, e.pressEventCamera, out var p);
        var x = (p.x - control.rect.xMin) / control.rect.width;
        if (choice.Slider ? x is < -0.08f or > 1.08f : x is < 0 or > 1) return;
        var step = choice.Slider ? Mathf.RoundToInt(x * (choice.Count - 1)) : Mathf.Min((int)(x * choice.Count), choice.Count - 1);
        if (step != choice.Get()) Change(Mathf.Clamp(step, 0, choice.Count - 1));
    }
}
