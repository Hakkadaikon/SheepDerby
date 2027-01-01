using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SheepDerby.Editor;

public static class ProjectSetup
{
    public const string Title = "おっさん羊ダービー";
    public const string ExeName = "SheepDerby";
    public const string Version = "1.0.0";

    public static void Apply(ScriptingImplementation backend = ScriptingImplementation.IL2CPP)
    {
        PlayerSettings.companyName = Title;
        PlayerSettings.productName = Title;
        PlayerSettings.bundleVersion = Version;
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.allowFullscreenSwitch = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend);
        PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Standalone, Il2CppCompilerConfiguration.Release);
        // 既定では GameAssembly.dll に、ビルドした PC のフォルダ名（PDB の場所）が入ってしまう
        PlayerSettings.SetAdditionalIl2CppArgs("--linker-flags=/PDBALTPATH:GameAssembly.pdb");
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
        // リフレクションを使うライブラリ（VContainer / MessagePipe）が削られないようにする。IL2CPP は無効にできない
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, backend is ScriptingImplementation.IL2CPP ? ManagedStrippingLevel.Minimal : ManagedStrippingLevel.Disabled);
        IncludeShaders("TextMeshPro/Mobile/Distance Field", "TextMeshPro/Distance Field", "TextMeshPro/Mobile/Bitmap", "TextMeshPro/Bitmap", "TextMeshPro/Sprite");
        AssetDatabase.SaveAssets();
    }

    /// <summary>ブラウザ版の設定。GitHub Pages は圧縮の種類を伝えるヘッダーを付けられないので、展開の処理をページ側に入れる。</summary>
    public static void ApplyWeb()
    {
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.WebGL, ApiCompatibilityLevel.NET_Standard);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.SetAdditionalIl2CppArgs(""); // Windows 用のリンカーの指定を外す
        PlayerSettings.WebGL.template = "PROJECT:SheepDerby";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        AssetDatabase.SaveAssets();
    }

    /// <summary>フォントは実行時に作るので、シーンから参照されない TMP のシェーダーを明示的に含める。</summary>
    static void IncludeShaders(params string[] names)
    {
        var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        var list = graphics.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in names)
        {
            var shader = Shader.Find(name);
            if (shader == null) { Debug.LogWarning($"[SD] shader not found: {name}"); continue; }
            if (Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == shader)) continue;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
        }
        graphics.ApplyModifiedPropertiesWithoutUndo();
    }
}
