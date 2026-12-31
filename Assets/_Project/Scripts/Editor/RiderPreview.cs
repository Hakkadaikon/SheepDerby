using System;
using SheepDerby.Editor.Characters;
using SheepDerby.Editor.Sheep;
using SheepDerby.Model.Characters;
using SheepDerby.View.Characters;
using SheepDerby.View.Sheep;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SheepDerby.Editor;

/// <summary>乗り手と羊の見た目を静止画で確かめる。Logs/preview に出す。</summary>
public static class RiderPreview
{
    public static void Run()
    {
        var people = CharacterBuilder.Build();
        var sheep = SheepBuilder.Build();
        Studio();
        for (var i = 0; i < Roster.All.Length; i++)
        {
            var z = -i * 40f;
            Put(people, sheep, i, new(0, 0, z), 215, new() { Speed = 14, Wool = 1 }, new() { Speed = 0.6f });
            Put(people, sheep, i, new(-1.9f, 0, z), 90, new() { Speed = 22, Wool = 1 }, new() { Speed = 1 });
            Preview.Shot($"rider-{i}", new(-0.9f, 1.5f, z - 5.2f), new(-0.9f, 1.0f, z), 34);
        }
        // 状態ごとの姿勢
        (string, SheepPose, RidePose)[] poses =
        [
            ("shorn", new() { Speed = 10, Wool = 0 }, new() { Speed = 0.4f }), ("air", new() { Speed = 20, Wool = 1, Air = 1 }, new() { Speed = 0.8f, Air = 1 }),
            ("ram", new() { Speed = 24, Wool = 1, Ram = 1 }, new() { Speed = 1, Ram = 1 }), ("hurt", new() { Speed = 6, Wool = 1, Startle = 1, Bleat = 1 }, new() { Speed = 0.2f, Hurt = 1 }),
            ("cheer", new() { Wool = 1, Golden = 1 }, new() { Cheer = 1 }), ("throw", new() { Speed = 20, Wool = 1 }, new() { Speed = 0.8f, Throw = 1 }), ("back", new() { Speed = 20, Wool = 1, Steer = 1 }, new() { Speed = 0.8f, Back = 1, Steer = 1 }), ("sad", new() { Wool = 1 }, new() { Sad = 1 }),
        ];
        for (var i = 0; i < poses.Length; i++) Put(people, sheep, i % Roster.All.Length, new((i % 4 - 1.5f) * 2.5f, 0, -400 - i / 4 * 40), 225, poses[i].Item2, poses[i].Item3);
        for (var i = 0; i < 2; i++) Preview.Shot($"poses-{i}", new(0, 1.7f, -408 - i * 40), new(0, 1.0f, -400 - i * 40), 38, 2000, 800);
        for (var i = 0; i < Roster.All.Length; i++) Preview.Shot($"face-{i}", new(-0.45f, 2.02f, -i * 40 - 1.75f), new(-0.10f, 1.92f, -i * 40), 24, 900, 900);
        Debug.Log("[SD] rider preview done");
    }

    static void Studio()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var sun = new GameObject("Sun").AddComponent<Light>();
        (sun.type, sun.intensity, sun.shadows, sun.color) = (LightType.Directional, 1.5f, LightShadows.Soft, new(1, 0.95f, 0.86f));
        sun.transform.rotation = Quaternion.Euler(42, 24, 0);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (new(0.52f, 0.60f, 0.72f), new(0.44f, 0.46f, 0.44f), new(0.24f, 0.23f, 0.17f));
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.transform.localScale = Vector3.one * 200;
        floor.GetComponent<MeshRenderer>().sharedMaterial = AssetUtil.Lit("PreviewFloor", new(0.45f, 0.52f, 0.30f), 0.05f);
    }

    internal static (SheepView, CharacterView) Put(CharacterCatalog people, SheepCatalog sheep, int who, Vector3 at, float yaw, SheepPose pose, RidePose ride)
    {
        var entry = Roster.All[who];
        var beast = SheepView.Create(sheep, entry.Sheep, null);
        beast.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        var rider = CharacterView.Create(people, who, beast.transform);
        for (var i = 0; i < 8; i++) beast.Apply(pose, 0.02f);
        ride.Time = 0.4f;
        (ride.Seat, ride.SeatRotation, ride.GripL, ride.GripR, ride.Bounce) = (beast.Seat, beast.SeatRotation, beast.GripL, beast.GripR, beast.Bounce);
        for (var i = 0; i < 30; i++) rider.Apply(ride, 0.1f);
        if (ride.Hurt > 0) rider.SetMouth(1, 1);
        return (beast, rider);
    }
}
