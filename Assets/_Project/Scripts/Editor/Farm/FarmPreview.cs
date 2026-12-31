using SheepDerby.Model.Courses;
using SheepDerby.View.Farm;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SheepDerby.Editor.Farm;

/// <summary>コースの景色を静止画で確かめる。</summary>
public static class FarmPreview
{
    public static void Silo() => Run(CourseId.SiloFarm);
    public static void Grain() => Run(CourseId.GrainRoad);
    public static void Barn() => Run(CourseId.BarnHill);
    public static void Hills() { Run(CourseId.GrainRoad); Run(CourseId.BarnHill); }

    static void Run(CourseId id)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var root = new GameObject("Farm").transform;
        var materials = new FarmMaterials();
        var view = CourseBuilder.Build(CourseCatalog.Get(id), materials, root);
        materials.Finish();
        SceneBuilder.PostProcess(root);
        view.Show(true);
        foreach (var t in Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Include)) { t.font = View.Fonts.Heading; t.ForceMeshUpdate(); }
        var course = CourseCatalog.Get(id);
        for (var i = 0; i < 6; i++)
        {
            var s = course.Length * i / 6 - 16;
            Vector3 a = Terrain.U(course.Center(course.Repeat(s))), b = Terrain.U(course.Center(course.Repeat(s + 14)));
            Preview.Shot($"farm-{(int)id}-{i}", a + Vector3.up * 2.6f, b + Vector3.up * 1.2f, 62, 1280, 720);
        }
        var c = new Terrain(course).Center;
        Preview.Shot($"farm-{(int)id}-top", c + new Vector3(0, 190, -190), c, 60, 1280, 720);
        Debug.Log("[SD] farm preview done");
    }
}
