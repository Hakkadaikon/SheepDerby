using System;
using System.Collections.Generic;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SheepDerby.View;

/// <summary>メニュー画面の土台。表示中だけ操作でき、最後に選んだ行を覚える。</summary>
public abstract class MenuScreen
{
    const float Seconds = 0.18f;

    readonly CanvasGroup group;
    readonly Action<UiSound> sound;
    protected readonly RectTransform Root;
    protected readonly List<MenuItem> Items = [];
    /// <summary>選んでいる行の説明。</summary>
    protected TextMeshProUGUI Help;
    readonly List<(RectTransform Rect, Vector2 Home, Vector2 From)> moves = [];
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

    protected static void Run(ReactiveCommand<Unit> command) => command.Execute(Unit.Default);

    protected MenuItem Button(Transform parent, string text, Icon? icon, Vector2 anchor, Vector2 at, Vector2 size, float font, string help, Action cancel, Action submit, Texture2D face = null) =>
        Add(MenuItem.Button(parent, text, icon, anchor, at, size, font, help, sound, cancel, submit, face));

    protected MenuItem Row(Transform parent, string text, Vector2 at, Vector2 size, float width, float font, string help, Action cancel, Choice choice) =>
        Add(MenuItem.Row(parent, text, at, size, width, font, help, sound, cancel, choice));

    MenuItem Add(MenuItem item)
    {
        item.Selected = x => { last = x.gameObject; if (Help != null) Help.text = x.Help; OnSelected(x); };
        Items.Add(item);
        return item;
    }

    protected virtual void OnSelected(MenuItem item) { }

    /// <summary>開いたときに from だけ離れた所から滑り込ませる。操作は最初からできる。</summary>
    protected RectTransform Enter(RectTransform rect, Vector2 from)
    {
        moves.Add((rect, rect.anchoredPosition, from));
        return rect;
    }

    public void Tick(float dt)
    {
        if (!Root.gameObject.activeSelf || age > 1) return;
        age += dt;
        var left = 1 - Mathf.Clamp01(age / Seconds);
        group.alpha = 1 - left;
        foreach (var (rect, home, from) in moves) rect.anchoredPosition = home + from * (left * left * left);
    }

    /// <summary>次に開いたとき、最初に選ばれている行。</summary>
    protected void Remember(GameObject row) => last = row;

    /// <summary>見せるか、操作できるか。別の画面が上に重なっている間は見えるが触れない。</summary>
    public void Set(bool visible, bool interactable)
    {
        var wasInteractable = Root.gameObject.activeSelf && group.interactable;
        if (visible && !Root.gameObject.activeSelf) { Root.gameObject.SetActive(true); age = 0; OnShow(); Tick(0); if (!RememberSelection) last = null; }
        else if (!visible && Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
        group.interactable = group.blocksRaycasts = interactable;
        if (visible && interactable && !wasInteractable) { foreach (var x in Items) x.Refresh(); Select(); }
    }

    protected virtual void OnShow() { }

    public bool IsActive => Root.gameObject.activeSelf && group.interactable;

    /// <summary>何も選ばれていない状態を作らない。マウスで余白を押した後もそのままキーで操作できる。</summary>
    public void Select()
    {
        if (EventSystem.current == null) return;
        var target = last != null && last.activeInHierarchy ? last : Items.Find(static x => x.gameObject.activeInHierarchy)?.gameObject;
        if (target != null) EventSystem.current.SetSelectedGameObject(target);
    }
}
