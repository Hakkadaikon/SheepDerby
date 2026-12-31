using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>メニューの1行。決定するだけの行と、左右で値を変える行の両方に使う。</summary>
public sealed class MenuItem : Selectable, ISubmitHandler, ICancelHandler, IPointerClickHandler
{
    /// <summary>選んだ行の帯が端まで伸びる時間（秒）。</summary>
    const float SweepSeconds = 0.08f;

    RectTransform bar;
    TextMeshProUGUI label, value;
    float sweep;
    Action submit, cancel;
    Action<int> adjust;
    Func<string> read;
    Action<UiSound> sound;

    public string Help { get; private set; }
    public string Label { get; private set; }
    public string Value => read?.Invoke() ?? "";
    /// <summary>タイトルの右下に大きく出す英字。</summary>
    public string Caption { get; set; } = "";
    /// <summary>選ばれている間に毎回呼ばれる。説明文の表示に使う。</summary>
    public Action<MenuItem> Selected { get; set; }
    /// <summary>左右で値を変えた後に呼ばれる。</summary>
    public Action<MenuItem> Changed { get; set; }
    /// <summary>左右で値を変えられる行か。</summary>
    public bool CanAdjust => adjust is not null;
    /// <summary>1つ右の値へ進める（動作確認用）。</summary>
    internal void Next() => adjust(1);

    public static MenuItem Create(Transform parent, string text, Vector2 position, Vector2 size, float fontSize, string help, Action<UiSound> sound, Action cancel, Action submit = null, Action<int> adjust = null, Func<string> read = null)
    {
        var rect = UiKit.Rect(parent, text, new(0, 1), position, size);
        var back = rect.Shape(UiKit.Faint, raycast: true);
        var item = rect.gameObject.AddComponent<MenuItem>();
        item.transition = Transition.None;
        item.targetGraphic = back;
        // 選んだ行は、白い帯が左から走って行の外まで突き抜ける
        item.bar = UiKit.Fill(rect, "Bar");
        item.bar.pivot = new(0, 0.5f);
        (item.bar.offsetMin, item.bar.offsetMax) = (new(-46, 0), new(26, 0));
        item.bar.Shape(UiKit.Paper);
        UiKit.Slab(item.bar, "Accent", new(0, 0.5f), new(-22, 0), new(14, size.y), UiKit.Yellow);
        item.label = UiKit.Text(rect, text, new(0, 0.5f), new(26, 0), new(size.x - 40, size.y), fontSize, UiKit.Paper);
        (item.Help, item.Label, item.sound, item.cancel, item.submit, item.adjust, item.read) = (help, text, sound, cancel, submit, adjust, read);
        if (read is not null)
        {
            item.value = UiKit.Text(rect, read(), new(1, 0.5f), new(-20, 0), new(size.x * 0.55f, size.y), fontSize, UiKit.Paper, adjust is null ? TextAlignmentOptions.Right : TextAlignmentOptions.Center);
            if (adjust is not null)
            {
                UiKit.Text(item.value.transform, "◀", new(0, 0.5f), new(4, 0), new(40, size.y), fontSize * 0.7f, UiKit.Gray, TextAlignmentOptions.Center);
                UiKit.Text(item.value.transform, "▶", new(1, 0.5f), new(-4, 0), new(40, size.y), fontSize * 0.7f, UiKit.Gray, TextAlignmentOptions.Center);
            }
        }
        item.Highlight(false);
        return item;
    }

    /// <summary>縦に並べ、端で反対側へ回るようにつなぐ。</summary>
    public static void Chain(IReadOnlyList<MenuItem> items)
    {
        for (var i = 0; i < items.Count; i++)
            items[i].navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = items[(i + items.Count - 1) % items.Count], selectOnDown = items[(i + 1) % items.Count] };
    }

    public void Refresh() { if (value != null) value.text = read(); }

    void Highlight(bool on)
    {
        if (bar == null) return;
        bar.gameObject.SetActive(on);
        sweep = Application.isPlaying ? 0 : SweepSeconds;
        Sweep();
        label.color = on ? UiKit.Ink : UiKit.Paper;
        if (value != null) value.color = label.color;
    }

    void Update()
    {
        if (sweep >= SweepSeconds) return;
        sweep += Time.unscaledDeltaTime;
        Sweep();
    }

    void Sweep() => bar.localScale = new(Mathf.Lerp(0.15f, 1, sweep / SweepSeconds), 1, 1);

    public override void OnSelect(BaseEventData e) { base.OnSelect(e); Highlight(true); Selected?.Invoke(this); }
    public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); Highlight(false); }
    public override void OnPointerEnter(PointerEventData e)
    {
        base.OnPointerEnter(e);
        if (IsInteractable() && EventSystem.current.currentSelectedGameObject != gameObject) { EventSystem.current.SetSelectedGameObject(gameObject); sound(UiSound.Move); }
    }

    public override void OnMove(AxisEventData e)
    {
        if (adjust is not null && e.moveDir is MoveDirection.Left or MoveDirection.Right) { Adjust(e.moveDir is MoveDirection.Left ? -1 : 1); return; }
        if (e.moveDir is MoveDirection.Up or MoveDirection.Down) sound(UiSound.Move);
        base.OnMove(e);
    }

    void Adjust(int direction) { adjust(direction); Refresh(); sound(UiSound.Move); Changed?.Invoke(this); }

    public void OnSubmit(BaseEventData e)
    {
        if (!IsInteractable()) return;
        if (submit is not null) { sound(UiSound.Submit); submit(); Refresh(); }
        else if (adjust is not null) Adjust(1); // 押して何も起きないボタンを作らない
    }

    public void OnCancel(BaseEventData e) { sound(UiSound.Cancel); cancel?.Invoke(); }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button is not PointerEventData.InputButton.Left || !IsInteractable()) return;
        if (adjust is null) { OnSubmit(e); return; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)value.transform, e.position, e.pressEventCamera, out var p);
        var rect = ((RectTransform)value.transform).rect;
        if (submit is not null && p.x < rect.xMin) OnSubmit(e); // 選んでから決定する行は、名前の側を押すと決定になる
        else Adjust(p.x < rect.center.x ? -1 : 1);
    }
}
