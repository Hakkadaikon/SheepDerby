using System.Linq;
using SheepDerby.Editor.Characters;
using SheepDerby.Editor.Farm;
using SheepDerby.Editor.Sheep;
using SheepDerby.Editor.Ui;
using SheepDerby.Model.Courses;
using SheepDerby.View;
using SheepDerby.View.Characters;
using SheepDerby.View.Farm;
using SheepDerby.View.Sheep;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MenuItem = UnityEditor.MenuItem;

namespace SheepDerby.Editor;

/// <summary>素材とシーンを全部コードから作る。何度実行しても同じ物ができる。</summary>
public static class SceneBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Main.unity";

    /// <summary>シーンと、シーンが使う生成物がそろっているか。取得した直後は無く、Build で作る。</summary>
    public static bool IsBuilt => System.IO.File.Exists(ScenePath) && System.IO.File.Exists(AssetUtil.Root + "/UiArt.asset");

    [MenuItem("Tools/おっさん羊ダービー/シーンを再生成")]
    public static void Build()
    {
        CharacterBuilder.Build();
        SheepBuilder.Build();
        Assemble();
    }

    /// <summary>人と羊は前に作った物を使い、残りを組み立てる。</summary>
    public static void Assemble()
    {
        ProjectSetup.Apply();
        var materials = new FarmMaterials();
        PropBuilder.Build(materials);
        materials.Finish();
        Studio.ShootModels(Load<CharacterCatalog>(CharacterBuilder.CatalogPath), Load<SheepCatalog>(SheepBuilder.CatalogPath), Load<FarmCatalog>(PropBuilder.CatalogPath));

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var farm = new GameObject("Farm").transform;
        PostProcess(farm);
        var courses = CourseCatalog.All.Select(x => CourseBuilder.Build(x, materials, farm)).ToArray();
        materials.Finish();
        foreach (var x in courses) x.gameObject.SetActive(false);
        for (var i = 0; i < courses.Length; i++)
        {
            courses[i].Show(true);
            foreach (var t in courses[i].GetComponentsInChildren<TMPro.TextMeshPro>()) { t.font = Fonts.Heading; t.ForceMeshUpdate(); }
            Studio.ShootCourse(CourseCatalog.All[i]);
            // 実行時に作るフォントは保存できないので、参照を残さない
            foreach (var t in courses[i].GetComponentsInChildren<TMPro.TextMeshPro>()) t.font = TMPro.TMP_Settings.defaultFontAsset;
            courses[i].Show(false);
        }

        Add<Fonts>("Fonts");
        Add<LocalInput>("Input");
        MainCamera();
        Add<Sfx>("Sfx");
        Add<Voices>("Voices");
        UiAssets.Configure(Add<RaceEffects>("Effects"));
        UiAssets.Configure(new GameObject("Ui", typeof(RectTransform)).AddComponent<UiRoot>());
        var objects = Add<FarmObjects>("Objects");
        (objects.catalog, objects.sheep) = (Load<FarmCatalog>(PropBuilder.CatalogPath), Load<SheepCatalog>(SheepBuilder.CatalogPath));
        var race = Add<RaceDriver>("Race");
        (race.people, race.sheep, race.courses) = (Load<CharacterCatalog>(CharacterBuilder.CatalogPath), Load<SheepCatalog>(SheepBuilder.CatalogPath), courses);
        race.ghostMaterial = AssetUtil.Save(new Material(Shader.Find("SheepDerby/Ghost")), "Ghost.mat");
        Add<CaptureDriver>("Capture");
        Add<GameLifetimeScope>("GameLifetimeScope");

        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ScenePath));
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new System.InvalidOperationException("シーンを保存できません");
        EditorBuildSettings.scenes = [new(ScenePath, true)];
        AssetDatabase.SaveAssets();
        Verify();
        Debug.Log($"[SD] scene built: {ScenePath}");
    }

    /// <summary>保存したシーンを開き直し、形や材質の参照が切れていないかを確かめる。</summary>
    static void Verify()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include);
        var broken = filters.Count(static x => x.GetComponent<TMPro.TMP_Text>() == null && x.sharedMesh == null)
            + Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Count(static x => x.GetComponent<TMPro.TMP_Text>() == null && x.sharedMaterials.Any(static m => m == null))
            + Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Sum(static x => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(x.gameObject));
        if (broken > 0) throw new System.InvalidOperationException($"参照の切れた部品が {broken} 個あります");
        Debug.Log($"[SD] scene verified: {filters.Length} meshes");
    }

    static T Add<T>(string name) where T : Component => new GameObject(name).AddComponent<T>();

    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset != null ? asset : throw new System.IO.FileNotFoundException(path);
    }

    static void MainCamera()
    {
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(RaceCamera)) { tag = "MainCamera" }.GetComponent<Camera>();
        (camera.clearFlags, camera.nearClipPlane, camera.farClipPlane, camera.fieldOfView) = (CameraClearFlags.Skybox, 0.12f, 900, 60);
        camera.allowHDR = true;
        var data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.stopNaN = true; // 遠くの細い形で計算が壊れた画素が、にじみで白く広がるのを防ぐ
        (data.antialiasing, data.antialiasingQuality) = (AntialiasingMode.SubpixelMorphologicalAntiAliasing, AntialiasingQuality.High);
    }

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
