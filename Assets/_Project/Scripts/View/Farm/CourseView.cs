using System;
using UnityEngine;

namespace SheepDerby.View.Farm;

/// <summary>コース1つ分の景色。使うコースだけを表示する。</summary>
public sealed class CourseView : MonoBehaviour
{
    public Material sky;
    public Color skyLight, sideLight, groundLight, haze;
    public float hazeNear, hazeFar;
    public Light sun;

    public void Show(bool on)
    {
        gameObject.SetActive(on);
        if (!on) return;
        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (skyLight, sideLight, groundLight);
        (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor) = (true, FogMode.Linear, haze);
        (RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = (hazeNear, hazeFar);
    }
}

/// <summary>コースの中で動く物や、触ると消える物の原型。PropBuilder が作る。</summary>
public sealed class FarmCatalog : ScriptableObject
{
    public GameObject box, bale, roll, bigRoll, tractor, clippers, hay, bell, fleece;
    /// <summary>牧羊犬。羊と同じ骨で動く。</summary>
    public Sheep.SheepCatalog dog;
    /// <summary>ItemId の順の絵。先頭は空。</summary>
    public Texture2D[] icons;
}
