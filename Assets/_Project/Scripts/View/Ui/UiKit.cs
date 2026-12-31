using SheepDerby.Model.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>画面の部品。暗いガラス板に水色の光る縁を付け、文字は白、見出しと値は水色にそろえる。</summary>
public static class UiKit
{
    public static readonly Color Cyan = Hex(0x3FDDF7), Pale = Hex(0xC4F5FF), Paper = Hex(0xF2FAFC), Dim = Hex(0x9CB8C1), Red = Hex(0xFF5B4D), Ink = Hex(0x04141B);

    static readonly Color
        PanelTop = new(0.02f, 0.17f, 0.22f, 0.94f), PanelBottom = new(0.008f, 0.07f, 0.10f, 0.96f),
        PlainTop = new(0.02f, 0.14f, 0.18f, 0.74f), PlainBottom = new(0.008f, 0.07f, 0.10f, 0.80f), PlainLine = new(0.45f, 0.80f, 0.88f, 0.42f),
        LitTop = new(0.10f, 0.62f, 0.76f, 0.96f), LitBottom = new(0.03f, 0.34f, 0.46f, 0.96f);

    public static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    public static Color ToColor(this Rgb c) => new Color32(c.R, c.G, c.B, 255);
    public static Color Alpha(this Color c, float a) => new(c.r, c.g, c.b, a);

    // ---- 位置 ----

    /// <param name="anchor">親のどこに付けるか (0〜1)。基準点も同じ場所になる</param>
    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.anchoredPosition = position;
        r.sizeDelta = size;
        return r;
    }

    public static RectTransform Fill(Transform parent, string name, float margin = 0)
    {
        var r = Rect(parent, name, new(0.5f, 0.5f), default, default);
        (r.anchorMin, r.anchorMax, r.offsetMin, r.offsetMax) = (Vector2.zero, Vector2.one, Vector2.one * margin, Vector2.one * -margin);
        return r;
    }

    // ---- 絵と板 ----

    public static Image Paint(this RectTransform r, Color color, Sprite sprite = null, bool raycast = false)
    {
        var i = r.gameObject.AddComponent<Image>();
        (i.sprite, i.color, i.raycastTarget) = (sprite, color, raycast);
        return i;
    }

    public static Image Symbol(Transform parent, Icon icon, Vector2 anchor, Vector2 position, float size, Color color) =>
        Rect(parent, icon.ToString(), anchor, position, Vector2.one * size).Paint(color, Icons.Of(icon));

    static Glass Glass(this RectTransform r, float corner, bool round, bool raycast)
    {
        var g = r.gameObject.AddComponent<Glass>();
        (g.Corner, g.Round, g.raycastTarget) = (corner, round, raycast);
        return g;
    }

    /// <summary>大きなガラス板。角を斜めに落とし、四隅を太く光らせ、中に淡い方眼を敷く。</summary>
    public static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, bool raycast = false)
    {
        var r = Rect(parent, name, anchor, position, size);
        var g = r.Glass(26, false, raycast).Tint(PanelTop, PanelBottom, Cyan, 22);
        g.Bracket = 46;
        var grid = Fill(r, "Grid", 14).Paint(Cyan.Alpha(0.035f), Icons.Grid);
        (grid.type, grid.pixelsPerUnitMultiplier) = (Image.Type.Tiled, 1);
        return r;
    }

    /// <summary>レース中に使う、光を抑えた小さな板。</summary>
    public static RectTransform Plate(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float corner = 12)
    {
        var r = Rect(parent, name, anchor, position, size);
        r.Glass(corner, false, false).Tint(PlainTop, PlainBottom, Cyan.Alpha(0.5f), 0).LineWidth = 1.5f;
        return r;
    }

    /// <summary>押せる板。Light で光らせる。</summary>
    public static Glass Key(this RectTransform r)
    {
        var g = r.Glass(10, false, true);
        g.Light(false);
        return g;
    }

    /// <summary>選ばれている板は水色に満たし、縁を光らせる。</summary>
    public static void Light(this Glass g, bool on) =>
        _ = on ? g.Tint(LitTop, LitBottom, Pale, 20) : g.Tint(PlainTop, PlainBottom, PlainLine, 0);

    /// <summary>細い棒。値の長さは返した塗りの Set で変える。</summary>
    public static Bar Bar(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        var back = Rect(parent, "Bar", anchor, position, size);
        var frame = back.Glass(0, false, false);
        frame.Tint(new(0, 0.05f, 0.07f, 0.6f), new(0, 0.05f, 0.07f, 0.6f), Pale.Alpha(0.35f), 0).LineWidth = 1;
        var fill = Rect(back, "Fill", new(0, 0.5f), default, size);
        return new(fill, fill.Glass(0, false, false).Tint(Color.Lerp(color, Color.white, 0.25f), color, color, 7), size);
    }

    /// <summary>区切りの細い線。</summary>
    public static void Rule(Transform parent, Vector2 anchor, Vector2 position, float width, bool fade = false) =>
        Rect(parent, "Rule", anchor, position, new(width, 2)).Paint(Cyan.Alpha(fade ? 0.8f : 0.32f), fade ? Icons.Fade : null);

    /// <summary>キーの絵。文字の長さに合わせた幅を返す。</summary>
    public static float KeyCap(Transform parent, string text, Vector2 anchor, Vector2 position, float height = 36)
    {
        var r = Rect(parent, "Key", anchor, position, new(height, height));
        r.Glass(6, true, false).Tint(new(0.02f, 0.06f, 0.08f, 0.75f), new(0.02f, 0.06f, 0.08f, 0.75f), Paper.Alpha(0.85f), 0).LineWidth = 1.5f;
        Text(r, text, new(0.5f, 0.5f), default, new(400, height), height * 0.58f, Paper, TextAlignmentOptions.Center).With(Fonts.Latin);
        var width = Mathf.Max(height, Measure(Fonts.Latin, text, height * 0.58f) + height * 0.6f);
        r.sizeDelta = new(width, height);
        return width;
    }

    // ---- 文字 ----

    public static TextMeshProUGUI Text(Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        var t = Rect(parent, "Text", anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = Fonts.Main;
        (t.text, t.fontSize, t.color, t.alignment, t.raycastTarget) = (text, fontSize, color, align, false);
        (t.textWrappingMode, t.overflowMode) = (TextWrappingModes.NoWrap, TextOverflowModes.Overflow);
        return t;
    }

    /// <summary>フォントを替える。</summary>
    public static TextMeshProUGUI With(this TextMeshProUGUI t, TMP_FontAsset font)
    {
        t.font = font;
        return t;
    }

    /// <summary>文字の幅。TextMeshPro の計測は、隠れている画面では 0 を返すので、フォントから直接求める。</summary>
    public static float Measure(TMP_FontAsset font, string text, float size)
    {
        var width = 0f;
        foreach (var x in text)
            width += font.HasCharacter(x, false, true) && font.characterLookupTable.TryGetValue(x, out var c) ? c.glyph.metrics.horizontalAdvance / font.faceInfo.pointSize * size : size; // 代わりのフォントで出る漢字は正方形
        return width;
    }

    /// <summary>板の無い所に置く文字に、暗い縁を付けて読めるようにする。</summary>
    public static TextMeshProUGUI Outlined(this TextMeshProUGUI t, float width = 0.12f)
    {
        t.fontMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
        t.outlineWidth = width;
        t.outlineColor = Ink.Alpha(0.85f);
        t.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, width * 0.6f);
        t.UpdateMeshPadding();
        return t;
    }

    // ---- 片付け ----

    /// <summary>子をすべて消す。静止画の確認では、その場で消さないと次の絵に残る。</summary>
    public static void Clear(Transform parent)
    {
        for (var i = parent.childCount - 1; i >= 0; i--) Discard(parent.GetChild(i).gameObject);
    }

    public static void Discard(GameObject x)
    {
        if (Application.isPlaying) Object.Destroy(x);
        else Object.DestroyImmediate(x);
    }
}

/// <summary>UiKit.Bar で作った棒の塗り。</summary>
public readonly record struct Bar(RectTransform Rect, Glass Fill, Vector2 Size)
{
    /// <param name="value">0〜1</param>
    public void Set(float value)
    {
        var width = Size.x * Mathf.Clamp01(value);
        Rect.gameObject.SetActive(width > 1);
        Rect.sizeDelta = new(width, Size.y);
    }

    public void Tint(Color color) => Fill.Tint(Color.Lerp(color, Color.white, 0.25f), color, color, 7);
}
