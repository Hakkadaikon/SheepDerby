using SheepDerby.Model.Balance;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Race;
using SheepDerby.View.Characters;
using SheepDerby.View.Sheep;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>走者1組。計算の状態を、羊と乗り手の姿勢に直す。</summary>
public sealed class RacerView
{
    readonly SheepView sheep;
    readonly CharacterView rider;
    readonly Transform root;
    readonly bool ghost;
    float wool = 1, air, ram, hurt, cheer, sad, back, thrown, startle, drift, pitch, bleat, golden, dust, spin;

    public Vector3 Position { get; private set; }
    /// <summary>進む向き（度）。ドリフトや転倒で体が回っていても変わらない。</summary>
    public float Yaw { get; private set; }
    public float GroundY { get; private set; }
    public Vector3 HeadTop => rider.Head.position + Vector3.up * 0.45f;
    public Vector3 Mouth => rider.Head.position;
    /// <summary>体の向き（度）。ドリフト中は進む向きからずれる。</summary>
    public float BodyYaw { get; private set; }
    public bool Stepped => sheep.Stepped;

    public RacerView(SheepCatalog sheepCatalog, CharacterCatalog people, int who, Transform parent, Material ghostMaterial = null)
    {
        var entry = Roster.All[who];
        sheep = SheepView.Create(sheepCatalog, entry.Sheep, parent);
        rider = CharacterView.Create(people, who, sheep.transform);
        root = sheep.transform;
        ghost = ghostMaterial != null;
        if (!ghost) return;
        sheep.Ghost(ghostMaterial);
        foreach (var r in rider.GetComponentsInChildren<Renderer>(true)) (r.sharedMaterial, r.shadowCastingMode) = (ghostMaterial, UnityEngine.Rendering.ShadowCastingMode.Off);
    }

    public void Destroy() => Object.Destroy(root.gameObject);

    /// <summary>このコマの出来事に合わせた身ぶり。</summary>
    public void On(in RaceEvent e, bool self)
    {
        switch (e.Kind)
        {
            case RaceEventKind.ItemUse when self: thrown = 0.55f; bleat = Mathf.Max(bleat, 0.4f); break;
            case RaceEventKind.Ram when self: bleat = 0.6f; break;
            case RaceEventKind.Bump: bleat = Mathf.Max(bleat, 0.35f); break;
            case RaceEventKind.RamHit when !self: case RaceEventKind.Spin when self: case RaceEventKind.Startle when self: case RaceEventKind.Shear when self: bleat = 1; break;
        }
    }

    public void Tick(Simulation sim, in Racer a, in Racer b, float alpha, float dt, int place, RaceEffects effects, float mouth)
    {
        var position = Vector3.Lerp(a.Position.ToUnity(), b.Position.ToUnity(), alpha);
        Yaw = Mathf.LerpAngle(a.Yaw * Mathf.Rad2Deg, b.Yaw * Mathf.Rad2Deg, alpha);
        Position = position;
        GroundY = sim.Course.Ground(b.S, b.Side);
        float Ease(float now, float goal, float rate) => Mathf.Lerp(now, goal, 1 - Mathf.Exp(-rate * dt));
        var rules = sim.Balance.Rules;
        var speed = Mathf.Lerp(a.Speed, b.Speed, alpha);
        var height = position.y - GroundY;

        air = Ease(air, b.Air && height > 0.25f ? 1 : 0, 12);
        ram = Ease(ram, b.Ramming ? 1 : 0, 18);
        hurt = Ease(hurt, b.Helpless ? 1 : 0, 14);
        startle = Ease(startle, b.Startle > 0 ? 1 : 0, 12);
        golden = Ease(golden, b.Golden > 0 ? 1 : 0, 8);
        // 刈られた毛は一瞬で消え、最後の1秒で生えそろう
        var length = b.Shorn > 0 ? Mathf.Clamp01(1 - b.Shorn / 60f) * 0.8f : 1;
        wool = length < wool ? Ease(wool, length, 30) : Mathf.MoveTowards(wool, length, dt * 1.6f);
        var done = b.Finished;
        cheer = Ease(cheer, done && place <= 3 || b.Golden > 0 && b.Golden > rules.GoldenFrames - 70 ? 1 : 0, 6);
        sad = Ease(sad, done && place > 3 ? 1 : 0, 4);
        back = Ease(back, (b.Before & Buttons.Back) != 0 ? 1 : 0, 9);
        thrown = Mathf.Max(0, thrown - dt);
        bleat = Mathf.Max(0, bleat - dt * 1.4f);
        drift = Ease(drift, b.DriftDir, 9);

        // 地面の傾き。空中では飛ぶ向きに合わせる
        var forward = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
        float slope;
        if (b.Air) slope = Mathf.Atan2(b.VerticalSpeed, Mathf.Max(8, Mathf.Abs(speed))) * 0.7f;
        else
        {
            var along = Vector3.Dot(forward, sim.Course.Forward(b.S).ToUnity());
            slope = Mathf.Atan2(sim.Course.Ground(b.S + 0.8f, b.Side) - sim.Course.Ground(b.S - 0.8f, b.Side), 1.6f) * along;
        }
        pitch = Ease(pitch, -slope * Mathf.Rad2Deg, 12);
        // 転ぶときは2回転する
        var turn = b.Spin > 0 ? 1 - (b.Spin - alpha) / rules.SpinFrames : 0;
        spin = turn > 0 ? Mathf.SmoothStep(0, 720, turn) : 0;
        var wobble = b.Stumble > 0 ? Mathf.Sin(b.Stumble * 0.55f) * 9 : 0;
        BodyYaw = Yaw + drift * 24 + spin + wobble;
        var steer = Mathf.Lerp(a.Steer, b.Steer, alpha);
        var lean = -steer * 5 * Mathf.Clamp01(speed / 15) - drift * 7;
        root.SetPositionAndRotation(position + Vector3.up * (b.Spin > 0 ? Mathf.Sin(Mathf.Clamp01(turn * 1.6f) * Mathf.PI) * 0.45f : 0), Quaternion.Euler(pitch, BodyYaw, lean + wobble * 0.6f));

        sheep.Apply(new()
        {
            Speed = speed * (b.Spin > 0 ? 0.3f : 1), Steer = steer * 0.8f + drift * 0.5f, Air = air, Ram = ram, Startle = startle,
            Joy = cheer * (speed < 4 ? 1 : 0), Wool = wool, Bleat = Mathf.Clamp01(bleat * 1.8f), Golden = golden,
        }, dt);
        var ride = new RidePose
        {
            Time = Time.time + b.Rider * 1.7f, Seat = sheep.Seat, SeatRotation = sheep.SeatRotation, GripL = sheep.GripL, GripR = sheep.GripR, Bounce = sheep.Bounce,
            Speed = Mathf.Clamp01(speed / rules.TopSpeed) * (done ? 0.35f : 1), Steer = steer + drift * 0.6f, Ram = ram, Air = air, Hurt = Mathf.Max(hurt, startle * 0.35f),
            Cheer = cheer, Sad = sad, Back = back, Throw = Mathf.Sin(Mathf.Clamp01(thrown / 0.55f) * Mathf.PI),
        };
        rider.Apply(ride, dt);
        if (ghost) return;
        rider.SetMouth(Mathf.Max(mouth, hurt * 0.7f), dt);

        // 無敵の間は点滅させ、続けて狙っても無駄だと伝える
        var blink = b.Golden <= 0 && b.Invuln > 0 && !b.Helpless ? 0.16f + 0.16f * Mathf.Sin(Time.time * 34) : 0;
        sheep.SetFlash(Color.white, blink);
        rider.SetFlash(Color.white, blink);
        if (dt > 0) Dust(b, position, forward * speed, speed, dt, effects, sim);
    }

    /// <summary>遠いときや後ろ姿では、目や眉などの細かい部品を描かない。</summary>
    public void Simplify(Vector3 eye)
    {
        var to = eye - root.position;
        var close = to.sqrMagnitude < 12 * 12 && Vector3.Dot(root.forward, to) > 0;
        var near = to.sqrMagnitude < 30 * 30;
        sheep.Detail(close, near);
        rider.Detail(close, near);
    }

    void Dust(in Racer r, Vector3 at, Vector3 velocity, float speed, float dt, RaceEffects effects, Simulation sim)
    {
        if (r.Air || Mathf.Abs(speed) < 4) return;
        effects.Floor = GroundY;
        var turned = Quaternion.Euler(0, BodyYaw, 0);
        var grass = Mathf.Abs(r.Side) > sim.Course.Half(r.S);
        for (dust += dt * Mathf.Lerp(4, 17, speed / 26) * (grass || r.Drifting ? 1.7f : 1); dust > 1; dust--)
        {
            var foot = at + turned * new Vector3(Random.Range(-0.2f, 0.2f), 0.02f, -0.45f);
            if (r.Drifting)
            {
                effects.Drift(at + turned * new Vector3(-0.22f, 0, -0.5f), velocity, r.DriftLevel);
                effects.Drift(at + turned * new Vector3(0.22f, 0, -0.5f), velocity, r.DriftLevel);
            }
            else effects.Kick(foot, velocity, Mathf.Clamp01(speed / 24), grass, r.InMud);
            if (r.Boost > 0 || r.Golden > 0) effects.Rush(at + Vector3.up * 0.8f, velocity, r.Golden > 0);
        }
    }
}
