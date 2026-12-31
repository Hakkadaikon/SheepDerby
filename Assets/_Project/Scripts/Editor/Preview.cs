using System.IO;
using UnityEngine;

namespace SheepDerby.Editor;

/// <summary>バッチモードから見た目を確認するための静止画。Logs/preview に出す。</summary>
public static class Preview
{
    public static void Shot(string name, Vector3 from, Vector3 to, float fov, int w = 1600, int h = 900)
    {
        var cam = new GameObject("PreviewCamera").AddComponent<Camera>();
        cam.transform.position = from;
        cam.transform.LookAt(to);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.15f;
        cam.farClipPlane = 900;
        cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.6f, 0.65f, 0.7f);
        UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render(); cam.Render(); // 1枚目は材質の準備が間に合わない
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        Directory.CreateDirectory("Logs/preview");
        File.WriteAllBytes($"Logs/preview/{name}.png", tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(cam.gameObject);
        Object.DestroyImmediate(rt);
    }
}
