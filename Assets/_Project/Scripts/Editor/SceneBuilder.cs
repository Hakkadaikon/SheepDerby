using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SheepDerby.Editor;

public static class SceneBuilder
{
    public static void PostProcess(Transform root)
    {
        const string path = AssetUtil.Root + "/Farm/PostProcess.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        T Add<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
        Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        var bloom = Add<Bloom>();
        bloom.threshold.Override(1.1f);
        bloom.intensity.Override(0.30f);
        bloom.scatter.Override(0.62f);
        var grade = Add<ColorAdjustments>();
        grade.postExposure.Override(0.10f);
        grade.contrast.Override(14);
        grade.saturation.Override(10);
        Add<Vignette>().intensity.Override(0.20f);
        AssetDatabase.SaveAssets();
        var volume = new GameObject("PostProcess").AddComponent<Volume>();
        volume.transform.SetParent(root, false);
        (volume.isGlobal, volume.sharedProfile) = (true, profile);
    }
}
