using SheepDerby.Model.Courses;
using SheepDerby.Model.Race;
using SheepDerby.ViewModel;
using MessagePipe;
using R3;
using UnityEngine;
using VContainer;

namespace SheepDerby.View;

/// <summary>羊を後ろから追うカメラ。速いほど引いて視野を広げ、当たると揺れる。</summary>
[RequireComponent(typeof(Camera))]
public sealed class RaceCamera : MonoBehaviour
{
    const float Distance = 5.1f, Height = 2.45f, Fov = 60;

    Camera view;
    SettingsViewModel settings;
    float yaw, shake, wide, rise, look;
    Vector3 center;

    public Camera Camera => view != null ? view : view = GetComponent<Camera>();
    /// <summary>この画面で操作している走者。揺れの強さを決めるのに使う。</summary>
    public int Listener { get; set; } = -1;

    [Inject]
    public void Construct(SettingsViewModel settings, ISubscriber<RaceEvent> events)
    {
        this.settings = settings;
        events.Subscribe(e => On(e)).AddTo(this);
    }

    void On(in RaceEvent e)
    {
        if (e.Racer != Listener && !(e.Kind is RaceEventKind.RamHit && e.Other == Listener)) return;
        var power = e.Kind switch
        {
            RaceEventKind.Spin => 0.9f, RaceEventKind.RamHit => 0.6f, RaceEventKind.MoverHit => 0.7f, RaceEventKind.Shear => 0.6f, RaceEventKind.BaleBreak => 0.45f,
            RaceEventKind.Wall => Mathf.Clamp(e.Value * 0.05f, 0.1f, 0.6f), RaceEventKind.Bump => 0.18f, RaceEventKind.Land => Mathf.Clamp(e.Value * 0.004f - 0.12f, 0, 0.5f), RaceEventKind.Startle => 0.4f, _ => 0,
        };
        shake = Mathf.Max(shake, power);
    }

    public void Snap(RacerView target)
    {
        (yaw, center, shake, wide, rise, look) = (target.Yaw, target.Position, 0, 0, 0, 0);
    }

    /// <param name="intro">合図までの残りの割合。1 から 0 へ減る</param>
    public void Tick(RacerView target, in Racer racer, Course course, float topSpeed, bool lookBack, float intro, float finished, float dt)
    {
        float Ease(float rate) => 1 - Mathf.Exp(-rate * dt);
        var spinning = racer.Spin > 0;
        yaw = Mathf.LerpAngle(yaw, target.Yaw, Ease(spinning ? 2 : 7.5f));
        center = new(target.Position.x, Mathf.Lerp(center.y, target.Position.y, Ease(racer.Air ? 7 : 14)), target.Position.z);
        var fast = Mathf.Clamp01(racer.Speed / topSpeed);
        wide = Mathf.Lerp(wide, racer.Boost > 0 || racer.Golden > 0 || racer.Ramming ? 1 : 0, Ease(5));

        // 上り坂では前が見えるよう低く、下りでは高く
        var slope = (course.Ground(racer.S + 7, racer.Side) - course.Ground(racer.S - 1, racer.Side)) / 8;
        rise = Mathf.Lerp(rise, Mathf.Clamp(-slope, -0.25f, 0.3f), Ease(3));

        var turn = yaw;
        float distance = Distance + fast * 0.7f + wide * 0.5f, height = Height + rise * 3.4f;
        if (lookBack) turn += 180;
        if (intro > 0)
        {
            // 始まる前に、横から回り込んで全員を見せる
            var t = Mathf.SmoothStep(0, 1, intro);
            (turn, distance, height) = (turn + t * 130, Mathf.Lerp(distance, 8.5f, t), Mathf.Lerp(height, 1.9f, t));
        }
        if (finished > 0)
        {
            var t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(finished / 1.6f));
            (turn, distance, height) = (turn + t * (155 + finished * 6), Mathf.Lerp(distance, 4.4f, t), Mathf.Lerp(height, 1.7f, t));
        }
        var rotation = Quaternion.Euler(0, turn, 0);
        var eye = center + Vector3.up * height - rotation * Vector3.forward * distance;
        // 地面や柵の外の丘に埋もれないようにする
        var spot = course.Project(new(eye.x, 0, eye.z), racer.S, 24);
        eye.y = Mathf.Max(eye.y, course.Center(spot.S).Y + 0.9f);
        var aim = center + Vector3.up * (lookBack || intro > 0.02f || finished > 0 ? 1.15f : 1.35f) + rotation * Vector3.forward * (lookBack || intro > 0.02f || finished > 0 ? 0 : 2.6f);

        shake = Mathf.Max(0, shake - dt * 1.9f);
        var amount = shake * shake * 0.35f * settings.CameraShake.Value;
        var now = Time.unscaledTime * 27;
        var jolt = new Vector3(Mathf.PerlinNoise(now, 1) - 0.5f, Mathf.PerlinNoise(now, 5) - 0.5f, 0) * (amount * 2);
        look = Mathf.Lerp(look, racer.DriftDir * 2.2f + racer.Steer * 0.8f, Ease(4));
        var facing = Quaternion.LookRotation(aim - eye);
        transform.SetPositionAndRotation(eye + facing * jolt, facing * Quaternion.Euler(0, 0, intro > 0 || finished > 0 ? 0 : -look + jolt.x * 8));
        Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, Fov + fast * 14 + wide * 12 - (finished > 0 ? 14 : 0), Ease(6));
    }
}
