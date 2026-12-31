using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace SheepDerby.View;

/// <summary>
/// 画面の文字に使うフォント。同梱した OFL のフォントから TMP のフォントを実行時に作り、漢字も必要な分だけ描く。
/// 同梱フォントに無い字と、店内の看板には Windows のフォントを使う。
/// </summary>
[DefaultExecutionOrder(-1000)]
public sealed class Fonts : MonoBehaviour
{
    /// <summary>斜体の傾き。UiKit.Lean と同じ比率にして、文字と板の角度を揃える。</summary>
    const byte Italic = 20;

    /// <summary>本文。ロックンロール One</summary>
    public static TMP_FontAsset Main => field != null ? field : field = Bundled("RocknRollOne-Regular.ttf", 60, 8, Sign);
    /// <summary>大きな見出し。デラゴシック One</summary>
    public static TMP_FontAsset Heading => field != null ? field : field = Bundled("DelaGothicOne-Regular.ttf", 96, 12, Main);
    /// <summary>英字と数字。Bebas Neue</summary>
    public static TMP_FontAsset Latin => field != null ? field : field = Bundled("BebasNeue-Regular.ttf", 110, 14, Heading);
    /// <summary>店内の看板と、上の3つに無い字。</summary>
    public static TMP_FontAsset Sign => field != null ? field : field = Installed();

    void Awake()
    {
        // 店内の看板だけ。画面の文字（TextMeshProUGUI）はこれより先に作られ、もう自分のフォントを持っている
        foreach (var text in FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include)) text.font = Sign;
    }

    static TMP_FontAsset Bundled(string file, int size, int padding, TMP_FontAsset fallback)
    {
        var asset = Load(Path.Combine(Application.streamingAssetsPath, "Fonts", file), 0, size, padding, GlyphRenderMode.SDFAA);
        if (asset == null)
        {
            Debug.LogWarning($"フォント {file} がありません。別のフォントを使います。");
            return fallback;
        }
        asset.fallbackFontAssetTable = [fallback];
        return asset;
    }

    static TMP_FontAsset Installed()
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        // (ファイル, TTC 内の番号)。先頭から見つかったものを主フォント、残りを代替にする
        (string, int)[] candidates = [("YuGothB.ttc", 1), ("meiryob.ttc", 0), ("BIZ-UDGothicB.ttc", 0), ("segoeuib.ttf", 0), ("msyhbd.ttc", 0), ("malgunbd.ttf", 0), ("seguisym.ttf", 0), ("msgothic.ttc", 0)];
        List<TMP_FontAsset> found = [];
        foreach (var (file, face) in candidates)
            if (Load(Path.Combine(folder, file), face, 52, 6, GlyphRenderMode.SDFAA) is { } asset) found.Add(asset);
        if (found is not [var first, ..])
        {
            Debug.LogWarning("日本語フォントが見つかりません。既定フォントを使います。");
            return TMP_Settings.defaultFontAsset;
        }
        first.fallbackFontAssetTable = found.GetRange(1, found.Count - 1);
        if (Load(Path.Combine(folder, "seguiemj.ttf"), 0, 64, 2, GlyphRenderMode.COLOR) is { } emoji) TMP_Settings.emojiFallbackTextAssets = [emoji];
        return first;
    }

    static TMP_FontAsset Load(string path, int face, int size, int padding, GlyphRenderMode mode)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var asset = TMP_FontAsset.CreateFontAsset(path, face, size, padding, mode, 2048, 2048);
            if (asset == null) return null;
            (asset.name, asset.italicStyle) = (Path.GetFileName(path), Italic);
            return asset;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"フォント {Path.GetFileName(path)} を読めません: {e.Message}");
            return null;
        }
    }
}
