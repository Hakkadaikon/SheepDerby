using System;
using MemoryPack;
using Microsoft.Extensions.Logging;
using SheepDerby.Model.Settings;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZLogger;

namespace SheepDerby.View;

/// <summary>
/// ブラウザで動く版だけの違い。PC のファイルを読めないので、調整表とフォントは Resources/Web から読む。
/// Resources/Web は、Editor の BuildScript.BuildWeb が WebSource と StreamingAssets から写し、ビルドが終わると消す。
/// </summary>
public static class Web
{
#if UNITY_WEBGL && !UNITY_EDITOR
    public static bool Is => true;
#else
    public static bool Is => false;
#endif

    /// <summary>スマホの GPU とメモリーに合わせて、描く細かさと影の範囲を抑える。</summary>
    public static void Lighten()
    {
        if (!Is || !Application.isMobilePlatform || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline) return;
        (pipeline.renderScale, pipeline.shadowDistance, pipeline.shadowCascadeCount, pipeline.msaaSampleCount) = (0.8f, 30, 1, 1);
    }

    public static T Load<T>(string name) where T : UnityEngine.Object
    {
        var asset = Resources.Load<T>("Web/" + name);
        return asset != null ? asset : throw new InvalidOperationException($"Resources/Web/{name} がありません");
    }
}

/// <summary>設定と記録を、ブラウザの保存領域（PlayerPrefs）に置く。壊れていれば初期値に戻る。</summary>
public sealed class WebSettingsStore(ILogger<WebSettingsStore> logger) : ISettingsStore
{
    public AppSettings Load() => Read<AppSettings>("settings") ?? new();
    public void Save(AppSettings settings) => Write("settings", MemoryPackSerializer.Serialize(settings));
    public Records LoadRecords() => Read<Records>("records") ?? new();
    public void SaveRecords(Records records) => Write("records", MemoryPackSerializer.Serialize(records));

    T Read<T>(string key) where T : class
    {
        try
        {
            if (PlayerPrefs.GetString(key) is { Length: > 0 } text) return MemoryPackSerializer.Deserialize<T>(Convert.FromBase64String(text));
        }
        catch (Exception e)
        {
            logger.ZLogWarning($"設定を読めないので使わずに続けます: {e.Message}");
        }
        return null;
    }

    void Write(string key, byte[] data)
    {
        try
        {
            PlayerPrefs.SetString(key, Convert.ToBase64String(data));
            PlayerPrefs.Save();
        }
        catch (Exception e)
        {
            logger.ZLogWarning($"設定を保存できません: {e.Message}");
        }
    }
}
