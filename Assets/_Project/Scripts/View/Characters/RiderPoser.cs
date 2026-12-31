using UnityEngine;

namespace SheepDerby.View.Characters;

/// <summary>羊に乗った1コマの様子。位置は羊の足元を原点にした m。</summary>
public struct RidePose
{
    public float Time;
    /// <summary>またがっている所と、その傾き。</summary>
    public Vector3 Seat;
    public Quaternion SeatRotation;
    /// <summary>つかむ所。左、右の順。</summary>
    public Vector3 GripL, GripR;
    /// <summary>走る速さ（最高速を1）。</summary>
    public float Speed;
    /// <summary>曲がる向き。右が正。</summary>
    public float Steer;
    /// <summary>頭突きの勢い・空中・やられた・喜び・落ち込み。どれも 0〜1。</summary>
    public float Ram, Air, Hurt, Cheer, Sad;
    /// <summary>後ろを振り返る。</summary>
    public float Back;
    /// <summary>片手を振り上げてアイテムを使う。</summary>
    public float Throw;
    /// <summary>1歩のはずみ。-1〜1。</summary>
    public float Bounce;
}

/// <summary>羊にしがみつく中年男性の姿勢を、RidePose から毎コマ計算する。</summary>
public sealed class RiderPoser(HumanRig rig, float scale)
{
    float lean, twist, head;

    public void Apply(in RidePose p, float dt)
    {
        rig.Step = Mathf.Max(dt, 0.001f);
        var follow = 1 - Mathf.Exp(-9 * dt);
        lean = Mathf.Lerp(lean, p.Steer, follow);
        twist = Mathf.Lerp(twist, p.Back, follow);
        head = Mathf.Lerp(head, p.Bounce, 1 - Mathf.Exp(-14 * dt)); // 頭は体より遅れて揺れる

        var s = 1 / scale;
        var flail = Mathf.Sin(p.Time * 21) * p.Hurt;
        var up = Mathf.Max(p.Cheer, p.Hurt * 0.8f);
        // 速いほど前へ伏せ、喜ぶ・やられるときはのけぞる
        var pitch = Mathf.Lerp(8, 38, p.Speed) + p.Ram * 16 - p.Air * 14 - up * 26 + p.Sad * 24 + p.Bounce * 3;
        var seat = p.SeatRotation;
        var pelvis = seat * Quaternion.Euler(pitch * 0.35f - 6, 0, -lean * 5);
        var chest = seat * Quaternion.Euler(pitch, lean * 7 + twist * 34, -lean * 15 + flail * 14);
        var look = seat * Quaternion.Euler(pitch * 0.12f - 4 + head * 5 + p.Sad * 34 - up * 14, lean * 20 + twist * 78, -lean * 6 + flail * 10);
        var hop = Mathf.Max(0, p.Bounce) * 0.030f * p.Speed + p.Air * 0.07f + p.Hurt * 0.05f;
        var position = (p.Seat + seat * new Vector3(lean * 0.035f, hop, 0)) * s + seat * new Vector3(0, 0.085f, 0);
        rig.SetTorso(position, pelvis, chest, look);

        // 曲がる側と反対の足を踏ん張る
        for (var i = 0; i < 2; i++)
        {
            var side = i == 0 ? -1f : 1f;
            var brace = Mathf.Max(0, -side * lean) * 0.05f;
            var kick = Mathf.Sin(p.Time * 17 + i * 2.4f) * p.Hurt * 0.12f;
            var foot = p.Seat + seat * new Vector3(side * (0.335f + brace + p.Air * 0.10f + p.Hurt * 0.14f), -0.60f + p.Air * 0.08f + p.Hurt * 0.14f + head * 0.012f, 0.06f - p.Speed * 0.10f + p.Sad * 0.06f + kick);
            rig.SetLeg(i, foot * s, seat * new Vector3(side * 0.62f, 0.25f, 1), -8 + p.Speed * 14, side * 22);
        }

        for (var i = 0; i < 2; i++)
        {
            var side = i == 0 ? -1f : 1f;
            var right = i == 1;
            rig.SetClavicle(i, 10 - up * 10, 6 + up * 16);
            var hold = right ? p.GripR : p.GripL;
            var free = Mathf.Max(up, right ? p.Throw : 0);
            // 手を離して振り上げる所。喜びは両手、投げるときは右手だけ
            var wave = Mathf.Sin(p.Time * 9 + i * 1.3f) * 0.07f * p.Cheer;
            var raised = p.Seat + seat * new Vector3(side * (0.40f + wave + flail * 0.10f), 1.02f + p.Cheer * 0.10f + flail * side * 0.12f, 0.12f + p.Throw * (right ? 0.18f : 0));
            var elbow = seat * new Vector3(side * 0.9f, -0.5f, -0.35f);
            if (free < 0.02f)
                rig.SetGrip(i, hold * s, elbow, seat * new Vector3(-side * 0.92f, 0.25f, 0.1f).normalized, 0.022f);
            else
                rig.SetArm(i, Vector3.Lerp(hold, raised, free) * s, elbow, seat * new Vector3(-side, 0, 0.3f));
        }
    }
}
