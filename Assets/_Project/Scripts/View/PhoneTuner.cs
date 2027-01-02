using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SheepDerby.View;

/// <summary>スマホで滑らかに動くよう、見た目への効きが小さい処理を切る。それでも遅い機種では描く細かさを下げ、速くならなければ（計算が詰まっているので）元に戻す。</summary>
public sealed class PhoneTuner : MonoBehaviour
{
    /// <summary>これより遅ければ下げる（秒）。</summary>
    const float Slow = 1 / 38f, Window = 1.5f, Lowest = 0.5f, Retry = 20;
    /// <summary>草と見物の羊を描く距離 (m) と、そのためのレイヤー。</summary>
    const float Near = 65;
    public const int NearLayer = 10;

    UniversalRenderPipelineAsset pipeline;
    float time, before, rest;
    int frames;

    void Start()
    {
        pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline == null) { enabled = false; return; }
        (pipeline.renderScale, pipeline.msaaSampleCount, pipeline.supportsHDR, pipeline.supportsCameraOpaqueTexture) = (0.7f, 1, false, false);
        (pipeline.shadowDistance, pipeline.shadowCascadeCount, pipeline.mainLightShadowmapResolution) = (16, 1, 512);
        if (Camera.main is var view && view != null)
        {
            var data = view.GetUniversalAdditionalCameraData();
            (data.antialiasing, data.stopNaN) = (AntialiasingMode.None, false);
        }
        if (Camera.main is var eye && eye != null)
        {
            var far = new float[32];
            far[NearLayer] = Near;
            eye.layerCullDistances = far;
        }
        var volume = FindAnyObjectByType<Volume>();
        if (volume != null && volume.profile.TryGet<Bloom>(out var bloom)) bloom.active = false;
        foreach (var x in FindObjectsByType<Light>(FindObjectsInactive.Include)) if (x.shadows is LightShadows.Soft) x.shadows = LightShadows.Hard;
        // 景色は影を落とさず、影を受けるだけにする
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (r.name.StartsWith("Grass", System.StringComparison.Ordinal)) r.gameObject.layer = NearLayer;
        }
    }

    void Update()
    {
        var delta = Time.unscaledDeltaTime;
        if (delta > 0.25f) { (time, frames) = (0, 0); return; } // 読み込みや、画面を離れていた間は数えない
        time += delta;
        frames++;
        if (time < Window) return;
        var now = time / frames;
        rest -= time;
        (time, frames) = (0, 0);
        if (before > 0 && now > before * 0.93f) (pipeline.renderScale, rest) = (pipeline.renderScale + 0.1f, Retry);
        before = 0;
        if (rest > 0 || now < Slow || pipeline.renderScale < Lowest + 0.05f) return;
        (pipeline.renderScale, before) = (pipeline.renderScale - 0.1f, now);
    }
}
