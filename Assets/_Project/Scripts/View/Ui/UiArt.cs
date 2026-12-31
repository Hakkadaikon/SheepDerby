using SheepDerby.Model.Balance;
using UnityEngine;
using UnityEngine.UI;

namespace SheepDerby.View;

/// <summary>画面で使う絵。3Dモデルから撮った物と、牧場の写真。</summary>
public sealed class UiArt : ScriptableObject
{
    /// <summary>ItemId の順。先頭は空。</summary>
    public Texture2D[] items;
    /// <summary>Roster.All の順。</summary>
    public Texture2D[] riders, faces;
    /// <summary>CourseId の順。</summary>
    public Texture2D[] courses;
    public Texture2D hero, title, menu;

    public Texture2D this[ItemId id] => items[(int)id];

    public static RawImage Put(Transform parent, Texture2D art, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var image = UiKit.Rect(parent, "Art", anchor, position, size).gameObject.AddComponent<RawImage>();
        (image.texture, image.raycastTarget) = (art, false);
        return image;
    }

    /// <summary>画面いっぱいの写真。</summary>
    public static void Cover(Transform parent, Texture2D photo, Color tint)
    {
        UiKit.Fill(parent, "Back").Paint(UiKit.Ink, raycast: true);
        var image = UiKit.Fill(parent, "Photo").gameObject.AddComponent<RawImage>();
        (image.texture, image.raycastTarget, image.color) = (photo, false, tint);
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        (fit.aspectMode, fit.aspectRatio) = (AspectRatioFitter.AspectMode.EnvelopeParent, photo.width / (float)photo.height);
    }
}
