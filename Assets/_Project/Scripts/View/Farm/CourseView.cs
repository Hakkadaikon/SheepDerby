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
    /// <summary>柵の外で見物する羊の居場所。w は向き（度）。</summary>
    public Vector4[] watchers = Array.Empty<Vector4>();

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
