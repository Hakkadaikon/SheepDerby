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
    public static readonly Model.Characters.SheepLook DogLook = new("牧羊犬", 0x1B1A1C, 0xF4F1EA, false, 0xC92A20);
    public const float DogScale = 0.74f;
    /// <summary>牧羊犬。羊と同じ骨で動く。</summary>
    public Sheep.SheepCatalog dog;


}
