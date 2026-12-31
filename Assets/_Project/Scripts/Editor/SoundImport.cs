using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor;

/// <summary>効果音の素材は、起動時に波形を整えるので、読み書きできる形で取り込む。</summary>
sealed class SoundImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        var importer = (AudioImporter)assetImporter;
        if (assetPath.StartsWith("Assets/_Project/Resources/Voice/"))
        {
            // 声は数が多いので、圧縮したまま持つ
            (importer.forceToMono, importer.loadInBackground) = (true, false);
            importer.defaultSampleSettings = importer.defaultSampleSettings with { loadType = AudioClipLoadType.CompressedInMemory, compressionFormat = AudioCompressionFormat.Vorbis, quality = 0.6f, preloadAudioData = true };
            return;
        }
        if (!assetPath.StartsWith("Assets/_Project/Resources/Sfx/")) return;
        (importer.forceToMono, importer.loadInBackground) = (true, false);
        importer.defaultSampleSettings = importer.defaultSampleSettings with
        {
            loadType = AudioClipLoadType.DecompressOnLoad, compressionFormat = AudioCompressionFormat.Vorbis, quality = 0.9f, preloadAudioData = true,
        };
    }
}
