using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace SheepDerby.View;

/// <summary>
/// 画面と看板の文字に使うフォント。Windows に入っているフォントから TMP のフォントを実行時に作り、漢字も必要な分だけ描く。
/// ブラウザ版は Windows のフォントを読めないので、再配布できるものを入れてある。
/// </summary>
[DefaultExecutionOrder(-1000)]
public sealed class Fonts : MonoBehaviour
{
    /// <summary>1つのファイルに幅と太さの違う字が入っている。番号の上16桁で、幅の狭い SemiBold を選ぶ。</summary>
    const int NarrowFace = 14 << 16;

    /// <summary>日本語。ゴシック体の太字</summary>
    public static TMP_FontAsset Main => field != null ? field : field = Installed();
    /// <summary>英字と数字。計器のような細身の Bahnschrift。無ければ日本語と同じ</summary>
    public static TMP_FontAsset Latin => field != null ? field : field = Narrow();

    void Awake()
    {
        // 牧場の看板。画面の文字（TextMeshProUGUI）はこれより先に作られ、もう自分のフォントを持っている
        foreach (var text in FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include)) text.font = Main;
    }

    /// <summary>ブラウザ版に入れたフォント。</summary>
    static TMP_FontAsset Bundled(string name, int size, int padding)
    {
        var asset = TMP_FontAsset.CreateFontAsset(Web.Load<Font>(name), size, padding, GlyphRenderMode.SDFAA, 2048, 2048);
        asset.name = name;
        return asset;
    }

    static TMP_FontAsset Narrow()
    {
        if (Web.Is)
        {
            var bebas = Bundled("BebasNeue-Regular", 90, 9);
            bebas.fallbackFontAssetTable = [Main];
            return bebas;
        }
        var asset = Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "bahnschrift.ttf"), NarrowFace, 90, 9, GlyphRenderMode.SDFAA);
        if (asset == null) return Main;
        asset.fallbackFontAssetTable = [Main];
        return asset;
    }

    static TMP_FontAsset Installed()
    {
        if (Web.Is) return Bundled("NotoSansJP-Bold", 52, 6);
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
            asset.name = Path.GetFileName(path);
            return asset;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"フォント {Path.GetFileName(path)} を読めません: {e.Message}");
            return null;
        }
    }
}
