using System;
using System.Collections.Generic;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Race;
using SheepDerby.View.Farm;
using SheepDerby.View.Sheep;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>コースの上の物。アイテム箱、干し草、羊の群れ、トラクター、飛んでくる物。</summary>
public sealed class FarmObjects : MonoBehaviour
{
    [SerializeField] internal FarmCatalog catalog;
    [SerializeField] internal SheepCatalog sheep;

    sealed class Moving { public Transform Root; public SheepView Beast; public Transform[] Wheels = []; public Vector3 Before; public float Turned; }

    readonly List<GameObject> boxes = [], bales = [];
    readonly List<Moving> movers = [];
    Moving[] shots = [];
    ShotKind[] kinds = [];
    Transform stage;
    RaceEffects effects;
    float trail;

    /// <param name="watchers">柵の外で見物する羊の居場所。w は向き</param>
    public void Begin(Simulation session, Vector4[] watchers, RaceEffects effects)
    {
        this.effects = effects;
        if (stage != null) Destroy(stage.gameObject);
        stage = new GameObject("Stage").transform;
        stage.SetParent(transform, false);
        boxes.Clear(); bales.Clear(); movers.Clear();
        var (course, state) = (session.Course, session.State);
        for (var i = 0; i < state.Boxes.Length; i++) boxes.Add(Put(catalog.box, course.At(course.Boxes[i]).ToUnity() + Vector3.up * 1.05f, 0));
        foreach (var x in course.Bales) bales.Add(Put(catalog.bale, course.At(x).ToUnity(), course.Yaw(x.S) * Mathf.Rad2Deg));
        for (var i = 0; i < course.Movers.Length; i++) movers.Add(Mover(course.Movers[i].Kind, i));
        (shots, kinds) = (new Moving[state.Shots.Length], new ShotKind[state.Shots.Length]);
        idle.Clear();
        for (var i = 0; i < watchers.Length; i += Web.Phone ? 2 : 1)
        {
            var beast = Beast(i + 7);
            beast.transform.SetPositionAndRotation(watchers[i], Quaternion.Euler(0, watchers[i].w, 0));
            idle.Add(beast);
        }
    }

    GameObject Put(GameObject prefab, Vector3 at, float yaw) => Instantiate(prefab, at, Quaternion.Euler(0, yaw, 0), stage);

    SheepView Beast(int seed)
    {
        ReadOnlySpan<int> wool = [0xF4EFE2, 0xEFE6D2, 0xFBF7EC, 0x4A4340, 0xE8DCC4];
        ReadOnlySpan<int> face = [0x2B2523, 0xE9D9C6, 0x3A302B, 0x171314, 0x5B4334];
        return SheepView.Create(sheep, new("群れの羊" + seed, wool[seed % 5], face[(seed * 3 + 1) % 5], false, 0x8A6A3A), stage, true);
    }

    Moving Mover(MoverKind kind, int i)
    {
        if (kind is MoverKind.Herd) { var beast = Beast(i); return new() { Root = beast.transform, Beast = beast }; }
        var root = Put(kind is MoverKind.Tractor ? catalog.tractor : catalog.bigRoll, default, 0).transform;
        return new() { Root = root, Wheels = kind is MoverKind.Tractor ? [root.Find("RearL"), root.Find("RearR"), root.Find("FrontL"), root.Find("FrontR")] : [] };
    }

    readonly List<SheepView> idle = [];

    public void Tick(Simulation session, float alpha, float dt, Vector3 eye)
    {
        var (course, state) = (session.Course, session.State);
        var now = state.Tick + alpha;
        for (var i = 0; i < boxes.Count; i++)
        {
            var ready = state.Boxes[i] == 0;
            if (boxes[i].activeSelf != ready) boxes[i].SetActive(ready);
            if (!ready) continue;
            boxes[i].transform.SetPositionAndRotation(course.At(course.Boxes[i]).ToUnity() + Vector3.up * (1.05f + Mathf.Sin(now * 0.05f + i) * 0.10f), Quaternion.Euler(0, now * 1.6f + i * 40, 0));
        }
        for (var i = 0; i < bales.Count; i++) { var ready = state.Bales[i] == 0; if (bales[i].activeSelf != ready) bales[i].SetActive(ready); }

        for (var i = 0; i < movers.Count; i++)
        {
            var x = course.Movers[i];
            Vector3 a = course.At(x.At(state.Tick)).ToUnity(), b = course.At(x.At(state.Tick + 1)).ToUnity();
            var at = Vector3.Lerp(a, b, alpha);
            var yaw = course.Yaw(x.At(state.Tick).S) * Mathf.Rad2Deg;
            var speed = (b - a).magnitude * Simulation.TicksPerSecond;
            Move(movers[i], x.Kind, at, yaw, speed > 200 ? 0 : speed, b - a, dt, x.Radius);
        }
        foreach (var x in idle)
            if ((x.transform.position - eye).sqrMagnitude < 70 * 70) x.Apply(new() { Wool = 1, Bleat = Mathf.Clamp01(Mathf.Sin(Time.time * 0.9f + x.transform.position.x) * 6 - 5) }, dt);

        trail += dt * 26;
        var puff = trail > 1;
        if (puff) trail %= 1;
        for (var i = 0; i < shots.Length; i++)
        {
            ref readonly var shot = ref state.Shots[i];
            if (kinds[i] != shot.Kind) { if (shots[i] is { } old) Destroy(old.Root.gameObject); shots[i] = shot.Kind is ShotKind.None ? null : Shot(shot.Kind); kinds[i] = shot.Kind; }
            if (shots[i] is not { } m) continue;
            var at = shot.Position.ToUnity();
            m.Before = m.Before == default || (at - m.Before).sqrMagnitude > 25 ? at : Vector3.Lerp(m.Before, at, 1 - Mathf.Exp(-30 * dt)); // 計算は60回/秒なので、間をなめらかにつなぐ
            effects.Floor = at.y;
            switch (shot.Kind)
            {
                case ShotKind.Clippers:
                    m.Root.SetPositionAndRotation(m.Before + Vector3.up * (0.95f + Mathf.Sin(now * 0.7f) * 0.03f), Quaternion.Euler(0, shot.Yaw * Mathf.Rad2Deg, Mathf.Sin(now * 1.9f) * 10));
                    if (puff) effects.Trail(m.Root.position, true);
                    break;
                case ShotKind.HayRoll:
                    m.Turned -= dt * 700 * Mathf.Clamp01(1.4f - shot.Age / 300f);
                    m.Root.SetPositionAndRotation(m.Before + Vector3.up * 0.72f, Quaternion.Euler(0, course.Yaw(shot.S) * Mathf.Rad2Deg, 0) * Quaternion.Euler(m.Turned, 0, 0));
                    if (puff && shot.Age < 260) effects.Trail(m.Before, false);
                    break;
                case ShotKind.Dog:
                    m.Root.SetPositionAndRotation(m.Before, Quaternion.Euler(0, shot.Yaw * Mathf.Rad2Deg, 0));
                    m.Beast.Apply(new() { Speed = 26, Wool = 1, Bleat = Mathf.Max(0, Mathf.Sin(now * 0.32f)) }, dt);
                    if (puff) effects.Kick(m.Before, m.Root.forward * 26, 1, false, false);
                    break;
            }
        }
    }

    Moving Shot(ShotKind kind)
    {
        if (kind is not ShotKind.Dog) return new() { Root = Put(kind is ShotKind.Clippers ? catalog.clippers : catalog.roll, default, 0).transform };
        var dog = SheepView.Create(catalog.dog, FarmCatalog.DogLook, stage);
        dog.transform.localScale = Vector3.one * FarmCatalog.DogScale;
        return new() { Root = dog.transform, Beast = dog };
    }

    void Move(Moving m, MoverKind kind, Vector3 at, float yaw, float speed, Vector3 step, float dt, float radius)
    {
        switch (kind)
        {
            case MoverKind.Herd:
                if (step.sqrMagnitude > 1e-6f) m.Turned = Mathf.MoveTowardsAngle(m.Turned, Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg, 260 * dt);
                m.Root.SetPositionAndRotation(at, Quaternion.Euler(0, m.Turned, 0));
                m.Beast.Apply(new() { Speed = speed, Wool = 1, Bleat = Mathf.Clamp01(Mathf.Sin(Time.time * 1.3f + yaw + at.z) * 5 - 4) }, dt);
                break;
            case MoverKind.Tractor:
                m.Root.SetPositionAndRotation(at + Vector3.up * (Mathf.Sin(Time.time * 31) * 0.008f), Quaternion.Euler(0, yaw, 0));
                m.Turned += speed * dt * Mathf.Rad2Deg;
                for (var i = 0; i < m.Wheels.Length; i++) m.Wheels[i].localRotation = Quaternion.Euler(m.Turned / (i < 2 ? 0.92f : 0.52f), 0, 0);
                break;
            default:
                m.Turned += speed * dt * Mathf.Rad2Deg / radius;
                m.Root.SetPositionAndRotation(at + Vector3.up * radius, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(m.Turned, 0, 0));
                break;
        }
    }
}
