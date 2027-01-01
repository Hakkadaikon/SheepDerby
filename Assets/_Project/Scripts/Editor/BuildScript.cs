using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SheepDerby.Editor;

public static class BuildScript
{
    /// <summary>配布版。C# を C++ に変換してネイティブにする。Unity の Windows Build Support (IL2CPP) と C++ コンパイラが要る。</summary>
    [MenuItem("Tools/おっさん羊ダービー/Windows版をビルド（IL2CPP）")]
    public static void BuildIl2Cpp() => Build(ScriptingImplementation.IL2CPP, ProjectSetup.ExeName);

    /// <summary>変換を待たずに動きを確かめる版。</summary>
    [MenuItem("Tools/おっさん羊ダービー/Windows版をビルド（確認用 Mono）")]
    public static void BuildMono()
    {
        try { Build(ScriptingImplementation.Mono2x, ProjectSetup.ExeName + "-Mono"); }
        finally { ProjectSetup.Apply(); } // 普段の設定は配布版と同じにしておく
    }

    /// <summary>モデルとシーンの生成からビルドまでを1回の起動で行う。</summary>
    public static void SceneAndIl2Cpp() { SceneBuilder.Build(); BuildIl2Cpp(); }
    public static void SceneAndMono() { SceneBuilder.Assemble(); BuildMono(); }

    static void Build(ScriptingImplementation backend, string folder)
    {
        // 前の版を開いたままだと上書きできないので、出力先のフォルダ名を環境変数で変えられるようにする
        if (Environment.GetEnvironmentVariable("SHEEPDERBY_BUILD") is { Length: > 0 } other) folder = other;
        var output = Path.GetFullPath($"Build/{folder}");
        if (!SceneBuilder.IsBuilt) SceneBuilder.Build();
        ProjectSetup.Apply(backend); // シーンの生成は設定を配布版に戻すので、そのあとで選ぶ
        // ログの出力元として、作った PC のフォルダ名が exe に残らないようにする
        var root = Path.GetFullPath(".");
        PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, [$"-pathmap:\"{root}\"=SheepDerby"]);
        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = [SceneBuilder.ScenePath],
                locationPathName = Path.Combine(output, ProjectSetup.ExeName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
            });
        }
        finally { PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, []); AssetDatabase.SaveAssets(); }
        Debug.Log($"[SD] build {report.summary.result} {backend} {report.summary.totalSize / 1024 / 1024}MB {report.summary.totalTime.TotalSeconds:F0}s errors={report.summary.totalErrors}");
        if (report.summary.result is not BuildResult.Succeeded) throw new BuildFailedException($"{backend} のビルドに失敗しました"); // バッチ実行では終了コードが 1 になる

        // 配布してはいけない、デバッグ用の中間生成物
        foreach (var pattern in (string[])["*_BackUpThisFolder_ButDontShipItWithYourGame", "*_BurstDebugInformation_DoNotShip"])
            foreach (var backup in Directory.GetDirectories(output, pattern)) Directory.Delete(backup, true);
        CheckPrivate(output, root);
        const string notices = "THIRD-PARTY-NOTICES.txt";
        if (File.Exists(notices)) File.Copy(notices, Path.Combine(output, notices), true);
        else Debug.LogWarning($"[SD] {notices} がまだありません");
        if (!Directory.Exists("Licenses")) return;
        Directory.CreateDirectory(Path.Combine(output, "Licenses"));
        foreach (var file in Directory.GetFiles("Licenses")) File.Copy(file, Path.Combine(output, "Licenses", Path.GetFileName(file)), true);
    }

    /// <summary>
    /// ブラウザ版。GitHub Pages に置ける形で Build/SheepDerby-Web に出す。
    /// 調整表とフォントは Resources/Web に写して中に入れ、終わったら消すので、Windows 版には混ざらない。
    /// </summary>
    [MenuItem("Tools/おっさん羊ダービー/ブラウザ版をビルド")]
    public static void BuildWeb()
    {
        const string resources = "Assets/_Project/Resources", bundled = resources + "/Web";
        var output = Path.GetFullPath($"Build/{ProjectSetup.ExeName}-Web");
        if (!SceneBuilder.IsBuilt) SceneBuilder.Build();
        ProjectSetup.Apply();
        ProjectSetup.ApplyWeb();
        var (size, root) = (EditorUserBuildSettings.overrideMaxTextureSize, Path.GetFullPath("."));
        BuildReport report;
        try
        {
            Directory.CreateDirectory(bundled);
            foreach (var file in Directory.GetFiles("WebSource/Fonts", "*.ttf")) File.Copy(file, Path.Combine(bundled, Path.GetFileName(file)), true);
            foreach (var file in Directory.GetFiles("Assets/StreamingAssets/Balance", "*.csv")) File.Copy(file, Path.Combine(bundled, Path.GetFileName(file)), true);
            Directory.CreateDirectory(bundled + "/Sfx");
            foreach (var clip in Resources.LoadAll<AudioClip>("Sfx"))
            {
                // Pack は素材をメモリーから外すので、名前は先に控える
                var name = clip.name;
                File.WriteAllBytes($"{bundled}/Sfx/{name}.bytes", View.SoundBank.Pack(clip) ?? throw new BuildFailedException($"効果音を読めません: {name}"));
            }
            AssetDatabase.Refresh();
            PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.WebGL, [$"-pathmap:\"{root}\"=SheepDerby"]);
            // スマホの GPU は PC 用の圧縮（DXT）を読めず、開くとメモリーが足りなくなる。絵だけが違うデータを別に作る
            BuildReport Make(string to, WebGLTextureSubtarget format, int max)
            {
                (EditorUserBuildSettings.webGLBuildSubtarget, EditorUserBuildSettings.overrideMaxTextureSize) = (format, max);
                AssetDatabase.Refresh();
                return BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = [SceneBuilder.ScenePath], locationPathName = to, target = BuildTarget.WebGL });
            }
            var phone = Path.GetFullPath($"Build/{ProjectSetup.ExeName}-Phone");
            report = Make(phone, WebGLTextureSubtarget.ASTC, PhoneTextureSize);
            if (report.summary.result is BuildResult.Succeeded) report = Make(output, WebGLTextureSubtarget.DXT, WebTextureSize);
            if (report.summary.result is BuildResult.Succeeded)
                File.Copy($"{phone}/Build/{ProjectSetup.ExeName}-Phone.data.unityweb", $"{output}/Build/{ProjectSetup.ExeName}-Phone.data.unityweb", true);
        }
        finally
        {
            AssetDatabase.DeleteAsset(bundled);
            (EditorUserBuildSettings.overrideMaxTextureSize, EditorUserBuildSettings.webGLBuildSubtarget) = (size, WebGLTextureSubtarget.Generic);
            PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.WebGL, []);
            ProjectSetup.Apply(); // Windows 版の設定に戻しておく
        }
        Debug.Log($"[SD] build {report.summary.result} Web {report.summary.totalSize / 1024 / 1024}MB {report.summary.totalTime.TotalSeconds:F0}s errors={report.summary.totalErrors}");
        if (report.summary.result is not BuildResult.Succeeded) throw new BuildFailedException("ブラウザ版のビルドに失敗しました");
        CheckPrivate(output, root);
        foreach (var file in Directory.GetFiles(Path.Combine(output, "Build"))) Debug.Log($"[SD] {Path.GetFileName(file)} {new FileInfo(file).Length / 1024}KB");
        File.Copy("THIRD-PARTY-NOTICES.txt", Path.Combine(output, "THIRD-PARTY-NOTICES.txt"), true);
        Directory.CreateDirectory(Path.Combine(output, "Licenses"));
        foreach (var file in Directory.GetFiles("Licenses")) File.Copy(file, Path.Combine(output, "Licenses", Path.GetFileName(file)), true);
    }

    /// <summary>ブラウザ版の絵の最大の大きさ。読み込む量を減らす。</summary>
    const int WebTextureSize = 1024, PhoneTextureSize = 512;

    /// <summary>作った PC のフォルダ名が残っていたら、配布できないので失敗させる。</summary>
    static void CheckPrivate(string output, string root)
    {
        foreach (var file in Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories))
        {
            if (Path.GetExtension(file) is not (".dll" or ".dat" or ".exe" or ".json" or ".config")) continue;
            var bytes = File.ReadAllBytes(file).AsSpan();
            if (bytes.IndexOf(Encoding.UTF8.GetBytes(root)) >= 0 || bytes.IndexOf(Encoding.Unicode.GetBytes(root)) >= 0)
                throw new BuildFailedException($"作った PC のフォルダ名が残っています: {Path.GetFileName(file)}");
        }
    }
}
