using System;
using System.Runtime.InteropServices;
using MemoryPack;
using Microsoft.Extensions.Logging;
using SheepDerby.Model.Settings;
using UnityEngine;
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

    // 中身はページ側の nostr.js。文字を打つ欄は、スマホのキーボードが使えるよう HTML で出す
    [DllImport("__Internal")] static extern void SheepNostrShare(string text);
    [DllImport("__Internal")] static extern void SheepNostrRelays();
    public static void Share(string text) => SheepNostrShare(text);
    public static void OpenRelays() => SheepNostrRelays();
    /// <summary>ページの入力欄に打った字を、ゲームが横取りしないようにする。</summary>
    static void ReleaseKeyboard() => WebGLInput.captureAllKeyboardInput = false;
#else
    public static bool Is => false;
    public static void Share(string text) { }
    public static void OpenRelays() { }
    static void ReleaseKeyboard() { }
#endif

    /// <summary>スマホのブラウザか。描く量を減らす。</summary>
    public static bool Phone { get; } = Is && Application.isMobilePlatform;

    /// <summary>始まるときに1度呼ぶ。</summary>
    public static void Begin()
    {
        ReleaseKeyboard();
        if (Phone) new GameObject("PhoneTuner").AddComponent<PhoneTuner>();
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
