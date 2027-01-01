using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SheepDerby.View;

/// <summary>スマホで滑らかに動くよう、見た目への効きが小さい処理を切る。それでも遅い機種では、描く細かさを少しずつ下げる。</summary>
public sealed class PhoneTuner : MonoBehaviour
{
    /// <summary>これより遅ければ下げる（秒）。</summary>
    const float Slow = 1 / 38f, Window = 1.5f, Lowest = 0.5f;

    UniversalRenderPipelineAsset pipeline;
    float time;
    int frames;

    void Start()
    {
        pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline == null) { enabled = false; return; }
        (pipeline.renderScale, pipeline.msaaSampleCount, pipeline.supportsHDR, pipeline.supportsCameraOpaqueTexture) = (0.8f, 1, false, false);
        (pipeline.shadowDistance, pipeline.shadowCascadeCount, pipeline.mainLightShadowmapResolution) = (22, 1, 1024);
        if (Camera.main is var view && view != null)
        {
            var data = view.GetUniversalAdditionalCameraData();
            (data.antialiasing, data.stopNaN) = (AntialiasingMode.None, false);
        }
        var volume = FindAnyObjectByType<Volume>();
        if (volume != null && volume.profile.TryGet<Bloom>(out var bloom)) bloom.active = false;
        // 景色は影を落とさず、影を受けるだけにする
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include)) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    void Update()
    {
        var delta = Time.unscaledDeltaTime;
        if (delta > 0.25f) { (time, frames) = (0, 0); return; } // 読み込みや、画面を離れていた間は数えない
        time += delta;
        frames++;
        if (time < Window) return;
        if (time / frames > Slow && pipeline.renderScale > Lowest + 0.01f) pipeline.renderScale -= 0.1f;
        (time, frames) = (0, 0);
    }
}
