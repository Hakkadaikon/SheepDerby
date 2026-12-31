using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SheepDerby.View;

/// <summary>メニュー画面の土台。表示中だけ操作でき、最後に選んだ行を覚える。</summary>
public abstract class MenuScreen
{
    readonly CanvasGroup group;
    readonly Action<UiSound> sound;
    protected readonly RectTransform Root;
    protected readonly List<MenuItem> Items = [];
    protected TextMeshProUGUI Help;
    internal IReadOnlyList<MenuItem> Rows => Items;
    readonly List<(RectTransform Rect, Vector2 Home, Vector2 From, float Delay)> moves = [];
    readonly List<(RectTransform Rect, float Speed)> spins = [];
    GameObject last;
    float age;

    protected MenuScreen(Transform parent, string name, Action<UiSound> sound)
    {
        this.sound = sound;
        Root = UiKit.Fill(parent, name);
        group = Root.gameObject.AddComponent<CanvasGroup>();
        Root.gameObject.SetActive(false);
    }

    protected virtual bool RememberSelection => true;

    protected MenuItem Item(Transform parent, string text, Vector2 at, Vector2 size, float font, string help, Action cancel, Action submit = null, Action<int> adjust = null, Func<string> read = null)
    {
        var item = MenuItem.Create(parent, text, Place(at, size), size, font, help, sound, cancel, submit, adjust, read);
        item.Selected = x => { last = x.gameObject; if (Help != null) Help.text = x.Help; OnSelected(x); };
        Enter((RectTransform)item.transform, new(-150, 0), 0.03f + Items.Count * 0.012f);
        Items.Add(item);
        return item;
    }

    /// <summary>行の位置を、画面ごとの斜めの線に合わせる。</summary>
    protected virtual Vector2 Place(Vector2 at, Vector2 size) => at;

    /// <summary>表示された直後に呼ばれる。文字の幅は、隠れている間は測れない。</summary>
    protected virtual void Arrange() { }

    protected virtual void OnSelected(MenuItem item) { }

    /// <summary>開いたときに from だけ離れた所から滑り込ませる。操作は最初からできる。</summary>
    protected RectTransform Enter(RectTransform rect, Vector2 from, float delay = 0)
    {
        moves.Add((rect, rect.anchoredPosition, from, delay));
        return rect;
    }

    /// <summary>表示中、回し続ける。</summary>
    protected void Spin(RectTransform rect, float degreesPerSecond) => spins.Add((rect, degreesPerSecond));

    /// <summary>深緑の面の奥で回る、歯車と、縄のような弧。</summary>
    protected void Emblem(Transform parent, Vector2 anchor, Vector2 position, float size, Color color)
    {
        var gear = UiKit.Rect(parent, "Gear", anchor, position, Vector2.one * size);
        gear.pivot = Vector2.one * 0.5f;
        gear.Shape(color, ShapeKind.Gear);
        Spin(gear, -7);
        Spin(UiKit.Arc(parent, anchor, position, size * 1.18f, 7, 0.62f, color), 16);
        Spin(UiKit.Arc(parent, anchor, position, size * 1.26f, 3, 0.8f, color), -11);
    }

    public void Tick(float dt)
    {
        if (!Root.gameObject.activeSelf) return;
        foreach (var (rect, speed) in spins) rect.Rotate(0, 0, speed * dt);
        const float seconds = 0.16f;
        if (age > 1) return;
        age += dt;
        foreach (var (rect, home, from, delay) in moves)
        {
            var left = 1 - Mathf.Clamp01((age - delay) / seconds);
            rect.anchoredPosition = home + from * (left * left * left);
        }
    }

    /// <summary>次に開いたとき、最初に選ばれている行。</summary>
    protected void Remember(GameObject row) => last = row;

    /// <summary>見せるか、操作できるか。別の画面が上に重なっている間は見えるが触れない。</summary>
    public void Set(bool visible, bool interactable)
    {
        var wasInteractable = Root.gameObject.activeSelf && group.interactable;
        if (visible && !Root.gameObject.activeSelf) { Root.gameObject.SetActive(true); age = 0; Arrange(); OnShow(); Tick(0); if (!RememberSelection) last = null; }
        else if (!visible && Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
        group.interactable = group.blocksRaycasts = interactable;
        if (visible && interactable && !wasInteractable) { foreach (var x in Items) x.Refresh(); Select(); }
    }

    protected virtual void OnShow() { }

    /// <summary>EventSystem の無い静止画の確認で、先頭の行を選んだ見た目にする。</summary>
    internal void PreviewSelect() { if (IsActive && Items.Find(static x => x.gameObject.activeSelf) is var x && x != null) x.OnSelect(null); }

    public bool IsActive => Root.gameObject.activeSelf && group.interactable;

    /// <summary>何も選ばれていない状態を作らない。マウスで余白を押した後もそのままキーで操作できる。</summary>
    public void Select()
    {
        if (EventSystem.current == null) return;
        var target = last != null && last.activeInHierarchy ? last : Items.Find(static x => x.gameObject.activeInHierarchy)?.gameObject;
        if (target != null) EventSystem.current.SetSelectedGameObject(target);
    }
}
