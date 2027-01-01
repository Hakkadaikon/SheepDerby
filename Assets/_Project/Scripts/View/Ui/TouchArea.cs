using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SheepDerby.View;

/// <summary>指で押している間だけ働く範囲。指ごとに別々に届くので、曲がりながらほかのボタンも押せる。</summary>
public sealed class TouchArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
{
    const int None = int.MinValue;

    int finger = None;

    /// <summary>触れた場所と、動かした場所。範囲の中の位置で渡す。</summary>
    public Action<Vector2> Pressed { get; set; }
    public Action<Vector2> Moved { get; set; }
    public Action Released { get; set; }

    public void OnPointerDown(PointerEventData e)
    {
        if (finger != None) return;
        finger = e.pointerId;
        Pressed?.Invoke(At(e));
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false; // 少しのずれもすぐ曲がりに使う
    public void OnDrag(PointerEventData e) { if (e.pointerId == finger) Moved?.Invoke(At(e)); }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Release(); }

    /// <summary>押したまま画面が変わると、離した知らせが来ない。</summary>
    void OnDisable() => Release();

    void Release()
    {
        if (finger == None) return;
        finger = None;
        Released?.Invoke();
    }

    Vector2 At(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var p);
        return p;
    }
}
