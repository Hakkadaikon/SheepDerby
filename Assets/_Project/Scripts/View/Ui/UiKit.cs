using System;
using SheepDerby.Model.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>画面の部品。白と深緑の斜めの板に、画面ごとの差し色を1色だけ重ねる共通の見た目。</summary>
public static class UiKit
{
    /// <summary>高さ1あたり右へずれる量。板、文字、行の並びをすべてこの角度に揃える。</summary>
    public const float Lean = 0.2f;

    public static readonly Color Yellow = Hex(0xFFC93A), Ink = Hex(0x11201A), Paper = Color.white, Red = Hex(0xE23A2E), Cyan = Hex(0x4FCBF5), Blue = Hex(0x2D74C4), Violet = Hex(0x3F8F4A), Gray = Hex(0xA3A3AD), Shade = new(0.05f, 0.10f, 0.08f, 0.84f), Faint = new(1, 1, 1, 0.035f);

    public static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    public static Color ToColor(this Rgb c) => new Color32(c.R, c.G, c.B, 255);

    static Sprite circle, ring, arrow;
    public static Sprite Circle => circle != null ? circle : circle = Make(256, 256, (x, y) => 126 - new Vector2(x - 128, y - 128).magnitude);
    public static Sprite Ring => ring != null ? ring : ring = Make(256, 256, (x, y) => 5 - Mathf.Abs(new Vector2(x - 128, y - 128).magnitude - 121));
    public static Sprite Arrow => arrow != null ? arrow : arrow = Make(64, 64, (x, y) => Mathf.Min(y - 6, (58 - y) * 0.5f - Mathf.Abs(x - 32) + 2) * 0.9f);

    static Sprite Make(int w, int h, Func<float, float, float> sdf)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        var px = new Color32[w * h];
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) px[y * w + x] = new(255, 255, 255, (byte)(Mathf.Clamp01(sdf(x + 0.5f, y + 0.5f) + 0.5f) * 255));
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new(0, 0, w, h), new(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
    }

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

    public static Image Paint(this RectTransform r, Color color, Sprite sprite = null, bool raycast = false)
    {
        var i = r.gameObject.AddComponent<Image>();
        (i.sprite, i.color, i.raycastTarget) = (sprite, color, raycast);
        return i;
    }

    public static Shape Shape(this RectTransform r, Color color, ShapeKind kind = ShapeKind.Slab, float taper = 1, bool raycast = false)
    {
        var s = r.gameObject.AddComponent<Shape>();
        (s.Kind, s.Taper, s.color, s.raycastTarget) = (kind, taper, color, raycast);
        return s;
    }

    /// <summary>斜めの板。</summary>
    public static RectTransform Slab(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color, float taper = 1)
    {
        var r = Rect(parent, name, anchor, position, size);
        r.Shape(color, taper: taper);
        return r;
    }

    /// <summary>円弧。回して使う。</summary>
    public static RectTransform Arc(Transform parent, Vector2 anchor, Vector2 position, float size, float width, float sweep, Color color)
    {
        var r = Rect(parent, "Arc", anchor, position, Vector2.one * size);
        r.pivot = Vector2.one * 0.5f;
        r.Shape(color, ShapeKind.Arc).Arc = (width, sweep);
        return r;
    }

    /// <summary>子をすべて消す。静止画の確認では、その場で消さないと次の絵に残る。</summary>
    public static void Clear(Transform parent)
    {
        for (var i = parent.childCount - 1; i >= 0; i--) Discard(parent.GetChild(i).gameObject);
    }

    public static void Discard(GameObject x)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(x);
        else UnityEngine.Object.DestroyImmediate(x);
    }

    public static RectTransform Tilt(this RectTransform r, float degrees)
    {
        r.localRotation = Quaternion.Euler(0, 0, degrees);
        return r;
    }

    /// <summary>板の傾きに沿わせるための横のずれ。</summary>
    /// <param name="y">高さ height の領域の、上端から測った位置（下が負）</param>
    public static float Along(float y, float height) => (y + height * 0.5f) * Lean;

    public static TextMeshProUGUI Text(Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        var t = Rect(parent, "Text", anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = Fonts.Main;
        (t.text, t.fontSize, t.color, t.alignment, t.raycastTarget) = (text, fontSize, color, align, false);
        t.fontStyle = FontStyles.Italic; // 板と同じ角度に傾ける
        (t.textWrappingMode, t.overflowMode) = (TextWrappingModes.NoWrap, TextOverflowModes.Overflow);
        return t;
    }

    /// <summary>フォントを替える。</summary>
    public static TextMeshProUGUI With(this TextMeshProUGUI t, TMP_FontAsset font)
    {
        t.font = font;
        return t;
    }

    /// <summary>英字の見出し。単語の頭だけ大きくする。</summary>
    public static string Caps(string text)
    {
        var words = text.ToUpperInvariant().Split(' ');
        for (var i = 0; i < words.Length; i++) if (words[i] is [var head, _, ..] word) words[i] = $"{head}<size=80%>{word[1..]}</size>";
        return string.Join(' ', words);
    }

    /// <summary>背景が明るくても暗くても読めるよう、黒い縁取りを付ける。</summary>
    public static TextMeshProUGUI Outlined(this TextMeshProUGUI t, float width = 0.28f)
    {
        t.fontMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
        t.outlineWidth = width;
        t.outlineColor = Ink;
        t.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, width * 0.6f);
        t.UpdateMeshPadding();
        return t;
    }

}
