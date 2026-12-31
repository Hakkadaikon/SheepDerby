using System;
using System.IO;
using SheepDerby.Editor.Farm;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Courses;
using SheepDerby.View.Characters;
using SheepDerby.View.Farm;
using SheepDerby.View.Sheep;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace SheepDerby.Editor;

/// <summary>画面で使う絵を、ゲームの3Dモデルから撮る。背景は透明にする。</summary>
public static class Studio
{
    const string Folder = "Ui";
    static string PathOf(string name) => $"{AssetUtil.Root}/{Folder}/{name}.png";

    public static Texture2D Icon(ItemId id) => Load($"Item{id}");
    public static Texture2D Rider(int i) => Load($"Rider{i}");
    public static Texture2D Face(int i) => Load($"Face{i}");
    public static Texture2D Course(int i) => Load($"Course{i}");
    public static Texture2D Hero => Load("Hero");

    static Texture2D Load(string name)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(PathOf(name));
        return t != null ? t : throw new FileNotFoundException(name);
    }

    public static void ShootModels(CharacterCatalog people, SheepCatalog sheep, FarmCatalog farm)
    {
        Directory.CreateDirectory($"{AssetUtil.Root}/{Folder}");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        Sun(new(38, 28, 0), 1.7f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (new(0.72f, 0.78f, 0.88f), new(0.62f, 0.60f, 0.56f), new(0.40f, 0.37f, 0.30f));
        (RenderSettings.skybox, RenderSettings.fog) = (null, false);

        (ItemId, GameObject, Vector3, float)[] items =
        [
            (ItemId.Hay, farm.hay, new(20, 30, 0), 0.78f), (ItemId.Clippers, farm.clippers, new(-32, 40, 20), 1.0f), (ItemId.HayRoll, farm.roll, new(14, 40, 0), 2.2f),
            (ItemId.Bell, farm.bell, new(8, 20, 14), 0.86f), (ItemId.Golden, farm.fleece, new(14, 30, 0), 0.76f),
        ];
        foreach (var (id, prefab, turn, size) in items)
        {
            var go = Object.Instantiate(prefab, Vector3.zero, Quaternion.Euler(turn));
            Shot("Item" + id, new(0, 0, -6), Vector3.zero, 2 * Mathf.Atan(size / 12) * Mathf.Rad2Deg * 1.05f, 256, 256);
            Object.DestroyImmediate(go);
        }
        var dog = SheepView.Create(farm.dog, FarmCatalog.DogLook, null);
        dog.transform.rotation = Quaternion.Euler(0, 205, 0);
        for (var i = 0; i < 6; i++) dog.Apply(new() { Speed = 14, Bleat = 0.9f }, 0.03f);
        Shot("Item" + ItemId.Dog, new(-0.15f, 0.95f, -7), new(-0.12f, 0.70f, 0), 13.4f, 256, 256);
        Object.DestroyImmediate(dog.gameObject);

        for (var i = 0; i < Roster.All.Length; i++)
        {
            var (beast, rider) = RiderPreview.Put(people, sheep, i, Vector3.zero, 214, new() { Speed = 16, Wool = 1 }, new() { Speed = 0.35f });
            Shot("Rider" + i, new(-0.1f, 1.5f, -6.4f), new(-0.02f, 1.02f, 0), 20.5f, 640, 640);
            var head = rider.Head.position + Vector3.up * 0.08f;
            Shot("Face" + i, head + new Vector3(0.02f, 0.02f, -3), head, 7.6f, 128, 128);
            Object.DestroyImmediate(beast.gameObject);
        }
        // タイトルの3組
        (int Who, Vector3 At, float Yaw, SheepPose Sheep, RidePose Ride)[] hero =
        [
            (0, new(0.15f, 0, 0), 206, new() { Speed = 24, Wool = 1, Steer = 0.3f }, new() { Speed = 0.9f, Steer = 0.4f }),
            (2, new(-1.75f, 0.32f, 1.7f), 212, new() { Speed = 24, Wool = 1, Air = 0.9f }, new() { Speed = 0.5f, Air = 1, Cheer = 0.9f }),
            (1, new(1.75f, 0, 1.4f), 204, new() { Speed = 20, Wool = 1, Ram = 1 }, new() { Speed = 1, Ram = 0.8f }),
        ];
        foreach (var x in hero)
        {
            var (beast, rider) = RiderPreview.Put(people, sheep, x.Who, x.At, x.Yaw, x.Sheep, x.Ride);
            if (x.Who != 0) rider.SetMouth(0.8f, 1);
            if (x.Who == 1) beast.Apply(x.Sheep with { Bleat = 1 }, 0.02f);
        }
        Shot("Hero", new(-0.3f, 0.85f, -5.6f), new(-0.09f, 1.06f, 0.6f), 29, 1500, 1080);
        AssetDatabase.SaveAssets();
    }

    /// <summary>コースの紹介に使う景色。コースを出している間に呼ぶ。</summary>
    public static void ShootCourse(Course course)
    {
        var (s, up, ahead) = course.Id switch { CourseId.SiloFarm => (course.Length - 26, 4.2f, 30f), CourseId.GrainRoad => (course.Length - 30, 4.6f, 30f), _ => (course.Length - 34, 5.0f, 34f) };
        var from = Farm.Terrain.U(course.At(s, -2)) + Vector3.up * up;
        var to = Farm.Terrain.U(course.At(course.Repeat(s + ahead), 2)) + Vector3.up * 2.4f;
        Save("Course" + (int)course.Id, Render(from, to, 58, 960, 540, null), false);
    }

    static void Sun(Vector3 angle, float power)
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        (sun.type, sun.intensity, sun.shadows, sun.color) = (LightType.Directional, power, LightShadows.Soft, new(1, 0.96f, 0.88f));
        sun.transform.rotation = Quaternion.Euler(angle);
        RenderSettings.sun = sun;
    }

    static void Shot(string name, Vector3 from, Vector3 to, float fov, int w, int h)
    {
        // 黒と白の背景で撮り、差から透け具合を求める。毛の縁もきれいに抜ける
        Color[] a = Render(from, to, fov, w * 2, h * 2, Color.black).GetPixels(), b = Render(from, to, fov, w * 2, h * 2, Color.white).GetPixels();
        var big = new Color[a.Length];
        for (var i = 0; i < a.Length; i++)
        {
            var alpha = Mathf.Clamp01(1 - ((b[i].r - a[i].r) + (b[i].g - a[i].g) + (b[i].b - a[i].b)) / 3);
            big[i] = alpha < 0.004f ? default : new(a[i].r / alpha, a[i].g / alpha, a[i].b / alpha, alpha);
        }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var (sum, weight) = (Vector3.zero, 0f);
                for (var k = 0; k < 4; k++)
                {
                    var c = big[(y * 2 + k / 2) * w * 2 + x * 2 + k % 2];
                    sum += new Vector3(c.r, c.g, c.b) * c.a;
                    weight += c.a;
                }
                t.SetPixel(x, y, weight <= 0 ? new(0.5f, 0.45f, 0.4f, 0) : new(sum.x / weight, sum.y / weight, sum.z / weight, weight / 4));
            }
        Save(name, t, true);
    }

    static Texture2D Render(Vector3 from, Vector3 to, float fov, int w, int h, Color? back)
    {
        var cam = new GameObject("Studio").AddComponent<Camera>();
        cam.transform.position = from;
        cam.transform.LookAt(to);
        (cam.fieldOfView, cam.nearClipPlane, cam.farClipPlane) = (fov, 0.1f, 900);
        (cam.clearFlags, cam.backgroundColor) = back is { } c ? (CameraClearFlags.SolidColor, c) : (CameraClearFlags.Skybox, Color.black);
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = back is null;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render(); cam.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(w, h, TextureFormat.RGB24, false);
        t.ReadPixels(new(0, 0, w, h), 0, 0);
        t.Apply();
        RenderTexture.active = null;
        Object.DestroyImmediate(cam.gameObject);
        Object.DestroyImmediate(rt);
        return t;
    }

    static void Save(string name, Texture2D t, bool alpha)
    {
        Directory.CreateDirectory($"{AssetUtil.Root}/{Folder}");
        var path = PathOf(name);
        File.WriteAllBytes(path, t.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        (importer.npotScale, importer.mipmapEnabled, importer.alphaIsTransparency, importer.textureCompression, importer.wrapMode) =
            (TextureImporterNPOTScale.None, true, alpha, TextureImporterCompression.CompressedHQ, TextureWrapMode.Clamp);
        importer.SaveAndReimport();
    }

    /// <summary>動く物と画面の絵をまとめて作り、並べて確かめる。</summary>
    public static void Run()
    {
        var materials = new FarmMaterials();
        var farm = PropBuilder.Build(materials);
        materials.Finish();
        ShootModels(AssetDatabase.LoadAssetAtPath<CharacterCatalog>(Characters.CharacterBuilder.CatalogPath), AssetDatabase.LoadAssetAtPath<SheepCatalog>(Sheep.SheepBuilder.CatalogPath), farm);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        Sun(new(40, 30, 0), 1.6f);
        GameObject[] row = [farm.box, farm.bale, farm.tractor, farm.bigRoll];
        for (var i = 0; i < row.Length; i++) Object.Instantiate(row[i], new(i * 3 - 4.5f, i is 0 ? 0.9f : i is 3 ? 1.6f : 0, 0), Quaternion.Euler(0, 215, 0));
        Preview.Shot("props", new(0, 3, -11), new(0, 1.1f, 0), 40, 1400, 600);
        Debug.Log("[SD] studio done");
    }
}
