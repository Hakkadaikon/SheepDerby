using System;
using UnityEngine;

namespace SheepDerby.View.Characters;

/// <summary>
/// 全キャラクターが共に使う骨格。全ボーンが「回転なし」の状態で基本姿勢になるよう作ってあるので、
/// ボーンの回転 = 基本姿勢からの差分 として扱える。座標はすべてルートのローカル空間（+Z が正面）。
/// Transform の読み書きは Unity 本体との往復で高くつくので、親子の計算は C# 側で済ませ、
/// 動くボーンに1回ずつ書き込むだけにする。
/// </summary>
public sealed class HumanRig : MonoBehaviour
{
    Transform[] bones;

    readonly Transform[] byId = new Transform[BoneIdNames.Count];
    readonly Vector3[] rest = new Vector3[BoneIdNames.Count];
    readonly Arm[] arms = new Arm[2];
    readonly Leg[] legs = new Leg[2];
    bool ready;

    // 直前の SetTorso の結果
    Vector3 pelvisPosition, chestPosition, headCenter;
    Quaternion pelvisRotation, chestRotation;

    public float HipHeight { get; private set; }
    public float AnkleHeight { get; private set; }

    /// <summary>前回からの秒数。肘や手首が、人の速さを超えて裏返らないようにするのに使う。</summary>
    public float Step { get; set; } = 1;

    /// <summary>胸のボーンの現在位置。</summary>
    public Vector3 ChestPosition => chestPosition;

    /// <summary>構造体のまま配列に置き、ref で参照する（コピーもヒープ確保もしない）。</summary>
    struct Arm
    {
        public Transform Clavicle, Upper, Lower, Hand;
        public Vector3 ClavicleOffset, UpperOffset; // 親のボーンから見た位置
        public Quaternion ClavicleRotation, UpperRestInverse, LowerRestInverse, HandRestInverse;
        public float UpperLength, LowerLength, Side;
        /// <summary>基本姿勢での、指先・親指側・手のひらの向き。</summary>
        public Vector3 Forward, Thumb, Palm;
        /// <summary>手首から中指の付け根までの長さ。</summary>
        public float Knuckle;
        /// <summary>前回の肘の向きと、握った手の向き。</summary>
        public Bearing Elbow, Grip;
        /// <summary>前回の前腕のねじれ（度）。</summary>
        public float Twist;
        /// <summary>いまの指の形。握る筒の半径と、筒が手を斜めに横切る角度。</summary>
        public float ShapeRadius, ShapeSlant;
    }

    /// <summary>軸 Axis に直角な向き Side。軸が動いたら一緒に傾ける。</summary>
    struct Bearing
    {
        public Vector3 Side, Axis;
    }

    struct Leg
    {
        public Transform Upper, Lower, Foot, Ball;
        public Vector3 UpperOffset;
        public Quaternion UpperRestInverse, LowerRestInverse;
        public float UpperLength, LowerLength;
    }

    public void Setup(Transform[] value)
    {
        bones = value;
        Initialize();
    }

    void Initialize()
    {
        if (ready) return;
        ready = true;
        foreach (var bone in bones)
        {
            if (!BoneIdNames.TryParse(bone.name, out var id)) continue;
            byId[(int)id] = bone;
            rest[(int)id] = transform.InverseTransformPoint(bone.position);
        }
        for (var id = 0; id < byId.Length; id++)
            if (byId[id] == null) throw new InvalidOperationException($"ボーンがありません: {(BoneId)id}");

        for (var side = 0; side < 2; side++)
        {
            arms[side] = CreateArm(side);
            legs[side] = CreateLeg(side);
        }
        HipHeight = Rest(BoneId.Pelvis).y;
        AnkleHeight = Rest(BoneId.FootL).y;
    }

    public Transform Bone(BoneId id) => byId[(int)id];
    public Vector3 Rest(BoneId id) => rest[(int)id];

    Arm CreateArm(int s)
    {
        var side = s == 0 ? -1f : 1f;
        Vector3 u = Rest(BoneId.UpperarmL + s), l = Rest(BoneId.LowerarmL + s), h = Rest(BoneId.HandL + s);
        Vector3 upperDir = (l - u).normalized, lowerDir = (h - l).normalized, handDir = (Rest(BoneId.Middle01L + s) - h).normalized;
        var across = Rest(BoneId.Index01L + s) - Rest(BoneId.Pinky01L + s);
        // 基本姿勢では手のひらは体の側を向く
        var palm = Vector3.Cross(across, handDir).normalized;
        if (palm.x * side > 0) palm = -palm;
        var thumb = Vector3.ProjectOnPlane(across, handDir).normalized;
        MakeFist(s, handDir, palm, thumb);
        return new()
        {
            Side = side, Forward = handDir, Thumb = thumb, Palm = palm, Knuckle = Vector3.Dot(Rest(BoneId.Middle01L + s) - h, handDir),
            Clavicle = Bone(BoneId.ClavicleL + s), Upper = Bone(BoneId.UpperarmL + s), Lower = Bone(BoneId.LowerarmL + s), Hand = Bone(BoneId.HandL + s),
            ClavicleOffset = Rest(BoneId.ClavicleL + s) - Rest(BoneId.Spine03),
            UpperOffset = u - Rest(BoneId.ClavicleL + s),
            ClavicleRotation = Quaternion.identity,
            UpperRestInverse = InverseLook(upperDir, Vector3.back),
            LowerRestInverse = InverseLook(lowerDir, Vector3.back),
            HandRestInverse = InverseLook(handDir, palm),
            UpperLength = (l - u).magnitude, LowerLength = (h - l).magnitude,
        };
    }

    Leg CreateLeg(int s)
    {
        Vector3 u = Rest(BoneId.ThighL + s), l = Rest(BoneId.CalfL + s), f = Rest(BoneId.FootL + s);
        return new()
        {
            Upper = Bone(BoneId.ThighL + s), Lower = Bone(BoneId.CalfL + s), Foot = Bone(BoneId.FootL + s), Ball = Bone(BoneId.BallL + s),
            UpperOffset = u - Rest(BoneId.Pelvis),
            UpperRestInverse = InverseLook((l - u).normalized, Vector3.forward),
            LowerRestInverse = InverseLook((f - l).normalized, Vector3.forward),
            UpperLength = (l - u).magnitude, LowerLength = (f - l).magnitude,
        };
    }

    // ---- 指 ----

    static readonly BoneId[] fingers = [BoneId.Index01L, BoneId.Middle01L, BoneId.Ring01L, BoneId.Pinky01L];
    /// <summary>指の骨から皮膚まで、手のひらの骨から皮膚までの厚み (m)。</summary>
    const float FingerThickness = 0.008f, PalmThickness = 0.013f;

    /// <summary>手首から筒の芯まで、指先の方向 (x) と手のひらの方向 (y) の距離。細い物は指の付け根、太い物は手のひらに当たる。</summary>
    static Vector2 Depth(in Arm a, float radius) => new(a.Knuckle - 0.010f - 0.5f * Mathf.Min(radius, 0.05f), radius + PalmThickness);

    /// <summary>何も持たない手は拳にする。</summary>
    void Fist(ref Arm a, int s)
    {
        if (a.ShapeRadius == 0) return;
        (a.ShapeRadius, a.ShapeSlant) = (0, 0);
        MakeFist(s, a.Forward, a.Palm, a.Thumb);
    }

    /// <summary>指を筒の表面に沿わせて巻く。各節を、筒に接する向きへ順に曲げる。</summary>
    void Wrap(ref Arm a, int s, float radius, float slant)
    {
        if (a.ShapeRadius == radius && Mathf.Abs(a.ShapeSlant - slant) < 1.5f) return;
        (a.ShapeRadius, a.ShapeSlant) = (radius, slant);
        var depth = Depth(a, radius);
        var tan = Mathf.Tan(slant * 0.5f * Mathf.Deg2Rad); // 指も少し斜めに巻くので、ずれは半分にする
        var wrist = Rest(BoneId.HandL + s);
        foreach (var finger in fingers)
        {
            var root = Rest(finger + s) - wrist;
            var at = new Vector2(Vector3.Dot(root, a.Forward), Vector3.Dot(root, a.Palm));
            var center = new Vector2(depth.x + Vector3.Dot(root, a.Thumb) * tan, depth.y);
            var parent = Quaternion.identity;
            var angle = 0f;
            for (var i = 0; i < 3; i++)
            {
                angle = Tangent(at, center, radius, angle, 1, i == 0 ? -12 : 0, i == 0 ? 90 : 100);
                var (sin, cos) = (Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
                Curl(finger + s, i, ref parent, Quaternion.LookRotation(a.Forward * cos + a.Palm * sin, a.Thumb) * InverseLook(SegmentDirection(finger + s, i), a.Thumb));
                at += new Vector2(cos, sin) * SegmentLength(finger + s, i);
            }
        }
        // 親指は反対の側から回して、指の上にかぶせる。太い物や平らな物では、開いて添える
        {
            var root = Rest(BoneId.Thumb01L + s) - wrist;
            var at = new Vector2(Vector3.Dot(root, a.Forward), Vector3.Dot(root, a.Palm));
            var center = new Vector2(depth.x + Vector3.Dot(root, a.Thumb) * tan, depth.y);
            var open = Mathf.InverseLerp(0.03f, 0.08f, radius);
            var parent = Quaternion.identity;
            var angle = 62f;
            for (var i = 0; i < 3; i++)
            {
                angle = Tangent(at, center, radius, angle, -1, i == 0 ? -40 : -75, i == 0 ? 25 : 0);
                var spread = Mathf.Lerp(i switch { 0 => 38, 1 => 12, _ => -8 }, i switch { 0 => 55, 1 => 48, _ => 40 }, open) * Mathf.Deg2Rad;
                var (sin, cos) = (Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
                var dir = (a.Forward * cos + a.Palm * sin) * Mathf.Cos(spread) + a.Thumb * Mathf.Sin(spread);
                var pole = a.Palm - a.Forward * 0.3f;
                Curl(BoneId.Thumb01L + s, i, ref parent, Quaternion.LookRotation(dir, pole) * InverseLook(SegmentDirection(BoneId.Thumb01L + s, i), pole));
                at += new Vector2(cos, sin) * (SegmentLength(BoneId.Thumb01L + s, i) * Mathf.Cos(spread));
            }
        }

        // turn が +1 なら筒を左に見て、-1 なら右に見て接する向き（度）。前の節からの曲がりは least〜most に収める
        static float Tangent(Vector2 at, Vector2 center, float radius, float previous, float turn, float least, float most)
        {
            var to = center - at;
            var angle = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg - turn * Mathf.Asin(Mathf.Clamp01((radius + FingerThickness) / Mathf.Max(to.magnitude, 0.001f))) * Mathf.Rad2Deg;
            return previous + Mathf.Clamp(Mathf.DeltaAngle(previous, angle), least, most);
        }
    }

    /// <param name="rotation">手首から見た向き</param>
    void Curl(BoneId first, int segment, ref Quaternion parent, Quaternion rotation)
    {
        Bone(first + segment * 2).localRotation = Quaternion.Inverse(parent) * rotation;
        parent = rotation;
    }

    /// <summary>指先の節には次のボーンが無いので、手前の節と同じ向きとみなす。</summary>
    Vector3 SegmentDirection(BoneId first, int segment)
    {
        var from = first + Math.Min(segment, 1) * 2;
        return (Rest(from + 2) - Rest(from)).normalized;
    }

    float SegmentLength(BoneId first, int segment) => segment == 2 ? SegmentLength(first, 1) * 0.85f : (Rest(first + segment * 2 + 2) - Rest(first + segment * 2)).magnitude;

    /// <summary>力いっぱい握った拳。</summary>
    void MakeFist(int s, Vector3 handDir, Vector3 palmDir, Vector3 thumbSide)
    {
        ReadOnlySpan<float> curl = [84, 176, 236];
        // 親指の各節の向き（指先方向, 親指側, 手のひら側）。人差し指・中指の外側に巻き付ける
        ReadOnlySpan<Vector3> thumb = [new(0.80f, 0.22f, 0.55f), new(0.55f, -0.25f, 0.80f), new(-0.05f, -0.95f, 0.30f)];

        // 基本姿勢では指が開いているので、開きを打ち消して平行に揃えてから曲げる
        foreach (var finger in fingers)
        {
            var parent = Quaternion.identity;
            for (var i = 0; i < 3; i++)
            {
                var r = curl[i] * Mathf.Deg2Rad;
                var dir = handDir * Mathf.Cos(r) + palmDir * Mathf.Sin(r);
                Curl(finger + s, i, ref parent, Quaternion.LookRotation(dir, thumbSide) * InverseLook(SegmentDirection(finger + s, i), thumbSide));
            }
        }
        var thumbParent = Quaternion.identity;
        for (var i = 0; i < 3; i++)
        {
            var dir = handDir * thumb[i].x + thumbSide * thumb[i].y + palmDir * thumb[i].z;
            Curl(BoneId.Thumb01L + s, i, ref thumbParent, Quaternion.LookRotation(dir, palmDir - handDir * 0.3f) * InverseLook(SegmentDirection(BoneId.Thumb01L + s, i), palmDir));
        }
    }

    /// <summary>骨盤の位置と、骨盤→胸→頭の向きを決める。腕脚より先に呼ぶ。</summary>
    public void SetTorso(Vector3 position, Quaternion pelvis, Quaternion chest, Quaternion head)
    {
        var spine1 = Quaternion.Slerp(pelvis, chest, 0.35f);
        var spine2 = Quaternion.Slerp(pelvis, chest, 0.7f);
        var neck = Quaternion.Slerp(chest, head, 0.5f);
        (pelvisPosition, pelvisRotation, chestRotation) = (position, pelvis, chest);
        chestPosition = position
            + pelvis * (Rest(BoneId.Spine01) - Rest(BoneId.Pelvis))
            + spine1 * (Rest(BoneId.Spine02) - Rest(BoneId.Spine01))
            + spine2 * (Rest(BoneId.Spine03) - Rest(BoneId.Spine02));
        headCenter = chestPosition + chest * (Rest(BoneId.Neck01) - Rest(BoneId.Spine03)) + neck * (Rest(BoneId.Head) - Rest(BoneId.Neck01)) + head * new Vector3(0, 0.09f, 0.02f);

        Bone(BoneId.Pelvis).SetPositionAndRotation(transform.TransformPoint(position), transform.rotation * pelvis);
        Bone(BoneId.Spine01).localRotation = Quaternion.Inverse(pelvis) * spine1;
        Bone(BoneId.Spine02).localRotation = Quaternion.Inverse(spine1) * spine2;
        Bone(BoneId.Spine03).localRotation = Quaternion.Inverse(spine2) * chest;
        Bone(BoneId.Neck01).localRotation = Quaternion.Inverse(chest) * neck;
        Bone(BoneId.Head).localRotation = Quaternion.Inverse(neck) * head;
    }

    /// <summary>from から to までの太さ radius の物が、胴と頭に入り込まないようにずらす量。体の前へ逃がすのを優先する。</summary>
    public Vector3 Clearance(Vector3 from, Vector3 to, float radius)
    {
        const int samples = 14;
        const float torso = 0.125f, skull = 0.105f;
        var inverse = Quaternion.Inverse(chestRotation);
        Vector3 a = inverse * (from - chestPosition), b = inverse * (to - chestPosition), head = inverse * (headCenter - chestPosition), moved = default;
        for (var pass = 0; pass < 8; pass++)
        {
            var deepest = 0f;
            Vector3 push = default;
            for (var i = 0; i <= samples; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)samples) + moved;
                if (p.y is > -0.36f and < 0.26f)
                {
                    var flat = new Vector2(p.x * 0.8f, p.z - 0.01f); // 胴は横に広い
                    if (torso + radius - flat.magnitude is var depth && depth > deepest) (deepest, push) = (depth, new Vector3(flat.x, 0, Mathf.Max(flat.y, 0) + 0.05f).normalized * depth);
                }
                var q = p - head;
                if (skull + radius - q.magnitude is var sunk && sunk > deepest) (deepest, push) = (sunk, (q + Vector3.forward * 0.04f).normalized * sunk);
            }
            if (deepest <= 0.001f) break;
            moved += push;
        }
        return chestRotation * moved;
    }

    /// <summary>鎖骨を前後・上下に回して、突きや振り上げに肩を乗せる。SetArm より先に呼ぶ。</summary>
    public void SetClavicle(int arm, float forwardDegrees, float upDegrees)
    {
        ref var a = ref arms[arm];
        var local = Quaternion.Euler(0, -a.Side * forwardDegrees, a.Side * upDegrees);
        a.ClavicleRotation = chestRotation * local;
        a.Clavicle.localRotation = local;
    }

    /// <summary>手首を target へ。elbow は肘を向ける方向、palm は手のひらの向き。</summary>
    public void SetArm(int arm, Vector3 target, Vector3 elbow, Vector3 palm)
    {
        ref var a = ref arms[arm];
        Fist(ref a, arm);
        var shoulder = Shoulder(a);
        target = Reachable(a, shoulder, target);
        elbow = Follow(ref a.Elbow, NaturalElbow(a, shoulder, target, elbow), (target - shoulder).normalized, 1500);
        palm = NaturalPalm(a, shoulder, target, elbow, palm);
        SolveTwoBone(shoulder, target, elbow, a.UpperLength, a.LowerLength, out var joint, out var end);
        ApplyArm(ref a, shoulder, joint, end, elbow, (end - joint).normalized, palm);
    }

    /// <summary>
    /// 棒を握った手を grip へ。axis は小指側から親指側への棒の向き。
    /// 棒は手を直角に横切るとは限らない。腕の延長に近い向きの棒は、手のひらを斜めに通して握り、手首の折れを小さくする。
    /// </summary>
    /// <returns>腕の長さに収めたうえで、実際に棒がある位置</returns>
    public Vector3 SetGrip(int arm, Vector3 grip, Vector3 elbow, Vector3 axis, float radius)
    {
        ref var a = ref arms[arm];
        var shoulder = Shoulder(a);
        var depth = Depth(a, radius);
        elbow = Follow(ref a.Elbow, NaturalElbow(a, shoulder, grip, elbow), (grip - shoulder).normalized, 1500);
        SolveTwoBone(shoulder, grip, elbow, a.UpperLength, a.LowerLength, out var joint, out var end);
        Vector3 square = default, hand = default, palm = default;
        var slant = 0f;
        for (var i = 0; i < 3; i++)
        {
            var lower = (end - joint).normalized;
            if (i < 2) square = Vector3.ProjectOnPlane(lower, axis).normalized;
            if (i == 1) square = Follow(ref a.Grip, square, axis, 3600);
            slant = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(Vector3.Dot(lower, axis), -1, 1)) * Mathf.Rad2Deg, -25, 38);
            hand = square * Mathf.Cos(slant * Mathf.Deg2Rad) + axis * Mathf.Sin(slant * Mathf.Deg2Rad);
            palm = a.Side * Vector3.Cross(square, axis);
            SolveTwoBone(shoulder, grip - hand * depth.x - palm * depth.y, elbow, a.UpperLength, a.LowerLength, out joint, out end);
        }
        ApplyArm(ref a, shoulder, joint, end, elbow, hand, palm);
        Wrap(ref a, arm, radius, slant);
        return end + hand * depth.x + palm * depth.y;
    }

    /// <summary>開いた手のひらを contact に当てる。palm は手のひらの向き。</summary>
    /// <returns>実際に手のひらが当たっている位置</returns>
    public Vector3 SetPalm(int arm, Vector3 contact, Vector3 elbow, Vector3 palm)
    {
        ref var a = ref arms[arm];
        var shoulder = Shoulder(a);
        elbow = Follow(ref a.Elbow, NaturalElbow(a, shoulder, contact, elbow), (contact - shoulder).normalized, 1500);
        SolveTwoBone(shoulder, contact, elbow, a.UpperLength, a.LowerLength, out var joint, out var end);
        Vector3 hand = default;
        for (var i = 0; i < 5; i++)
        {
            if (i < 4) hand = (hand + Vector3.ProjectOnPlane(end - joint, palm).normalized).normalized;
            if (i == 3) hand = Follow(ref a.Grip, hand, palm, 3600);
            SolveTwoBone(shoulder, contact - hand * (a.Knuckle * 0.75f) - palm * PalmThickness, elbow, a.UpperLength, a.LowerLength, out joint, out end);
        }
        ApplyArm(ref a, shoulder, joint, end, elbow, hand, palm);
        Wrap(ref a, arm, 0.45f, 0);
        return end + hand * (a.Knuckle * 0.75f) + palm * PalmThickness;
    }

    /// <summary>axis まわりの向きを、1秒に limit 度を超えない速さで目標へ近づける。腕が1コマで裏返るのを防ぐ。</summary>
    Vector3 Follow(ref Bearing last, Vector3 goal, Vector3 axis, float limit)
    {
        goal = Vector3.ProjectOnPlane(goal, axis).normalized;
        if (last.Side != default)
        {
            // 軸が大きく振られても裏返らないよう、前回の向きを軸の動きに沿って運ぶ
            var from = Vector3.ProjectOnPlane(Quaternion.FromToRotation(last.Axis, axis) * last.Side, axis);
            var turn = Vector3.SignedAngle(from, goal, axis);
            var most = limit * Step;
            if (Mathf.Abs(turn) > most) goal = Quaternion.AngleAxis(Mathf.Clamp(turn, -most, most), axis) * from.normalized;
        }
        last = new() { Side = goal, Axis = axis };
        return goal;
    }

    Vector3 Shoulder(in Arm a) => chestPosition + chestRotation * a.ClavicleOffset + a.ClavicleRotation * a.UpperOffset;

    // ---- 人の腕が動ける範囲 ----

    /// <summary>胸から見た向き。x は体の外側、z は胸の正面。</summary>
    Vector3 FromChest(in Arm a, Vector3 v)
    {
        v = Quaternion.Inverse(chestRotation) * v;
        v.x *= a.Side;
        return v;
    }

    Vector3 ToChest(in Arm a, Vector3 v)
    {
        v.x *= a.Side;
        return chestRotation * v;
    }

    /// <summary>肩より後ろへは少ししか回らず、体の内側へ入った手は胸より前にしか来られない。</summary>
    Vector3 Reachable(in Arm a, Vector3 shoulder, Vector3 target)
    {
        var v = FromChest(a, target - shoulder);
        var inside = Mathf.SmoothStep(0, 1, (0.08f - v.x) / 0.22f) * Mathf.Clamp01(1 - (v.y - 0.30f) / 0.15f);
        v.z = Mathf.Max(v.z, Mathf.Lerp(-0.30f, 0.14f, inside));
        return shoulder + ToChest(a, v);
    }

    /// <summary>手の位置から決まる自然な肘の向きに、姿勢ごとの希望を混ぜる。希望だけでは裏返りうる。</summary>
    Vector3 NaturalElbow(in Arm a, Vector3 shoulder, Vector3 target, Vector3 wish)
    {
        var dir = (target - shoulder).normalized;
        var v = FromChest(a, target - shoulder) / (a.UpperLength + a.LowerLength);
        // 手を体の近くに畳んでいる間は脇が締まり、伸ばすほど肘が外へ開く
        var open = Mathf.Clamp01((v.magnitude - 0.55f) / 0.3f);
        float up = Mathf.Clamp01(v.y * 1.4f) * Mathf.Max(open, Mathf.Clamp01((v.y - 0.35f) * 4)), across = Mathf.Clamp01(-v.x * 2) * open, back = Mathf.Clamp01(-v.z * 2) * (1 - up);
        var natural = new Vector3(0.45f, -1, -0.35f);
        natural = Vector3.Lerp(natural, new(1, -0.45f, -0.1f), across);
        natural = Vector3.Lerp(natural, new(1, -0.25f, -0.05f), up);
        natural = Vector3.Lerp(natural, new(0.6f, -0.3f, -1), back);
        return Vector3.ProjectOnPlane(ToChest(a, natural), dir).normalized * 1.3f + Vector3.ProjectOnPlane(wish, dir).normalized;
    }

    /// <summary>手のひらは、親指が上の状態から内外へ 80 度ずつしか返らない。</summary>
    static Vector3 NaturalPalm(in Arm a, Vector3 shoulder, Vector3 target, Vector3 elbow, Vector3 palm)
    {
        SolveTwoBone(shoulder, target, elbow, a.UpperLength, a.LowerLength, out var joint, out var end);
        var lower = (end - joint).normalized;
        var neutral = -a.Side * Vector3.Cross(lower, elbow);
        return Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(neutral, Vector3.ProjectOnPlane(palm, lower), lower), -80, 80), lower) * neutral;
    }

    void ApplyArm(ref Arm a, Vector3 shoulder, Vector3 joint, Vector3 end, Vector3 elbow, Vector3 handDir, Vector3 palm)
    {
        Vector3 upperDir = (joint - shoulder).normalized, lowerDir = (end - joint).normalized;
        var pole = Vector3.Cross(Vector3.Cross(end - shoulder, elbow), end - shoulder);

        var upper = Quaternion.LookRotation(upperDir, pole) * a.UpperRestInverse;
        // 前腕のねじれは手首と半分ずつ分ける
        var neutral = -a.Side * Vector3.Cross(lowerDir, pole);
        // 真裏を通るときに逆向きへ飛ばないよう、前回の続きの角度として読む
        var twist = a.Twist + Mathf.DeltaAngle(a.Twist, Vector3.SignedAngle(neutral, Vector3.ProjectOnPlane(palm, lowerDir), lowerDir));
        twist = Mathf.Clamp(Mathf.Clamp(twist, -100, 100), a.Twist - 2400 * Step, a.Twist + 2400 * Step);
        a.Twist = twist;
        var lower = Quaternion.AngleAxis(twist * 0.5f, lowerDir) * Quaternion.LookRotation(lowerDir, pole) * a.LowerRestInverse;
        var hand = Quaternion.LookRotation(handDir, palm) * a.HandRestInverse;

        a.Upper.localRotation = Quaternion.Inverse(a.ClavicleRotation) * upper;
        a.Lower.localRotation = Quaternion.Inverse(upper) * lower;
        a.Hand.localRotation = Quaternion.Inverse(lower) * hand;
    }

    /// <summary>足首を target へ。pitch は足の甲の角度（+でかかとが上がる）、yaw はつま先の開き。</summary>
    public void SetLeg(int leg, Vector3 target, Vector3 knee, float pitch, float yaw)
    {
        ref readonly var l = ref legs[leg];
        var hip = pelvisPosition + pelvisRotation * l.UpperOffset;
        SolveTwoBone(hip, target, knee, l.UpperLength, l.LowerLength, out var joint, out var end);
        var pole = Vector3.Cross(Vector3.Cross(end - hip, knee), end - hip);

        var upper = Quaternion.LookRotation(joint - hip, pole) * l.UpperRestInverse;
        var lower = Quaternion.LookRotation(end - joint, pole) * l.LowerRestInverse;
        var foot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch, 0, 0);
        l.Upper.localRotation = Quaternion.Inverse(pelvisRotation) * upper;
        l.Lower.localRotation = Quaternion.Inverse(upper) * lower;
        l.Foot.localRotation = Quaternion.Inverse(lower) * foot;
        // つま先と足は同じ軸（X）で回るので、差だけを書けばよい
        l.Ball.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -10, 60) * 0.4f - pitch, 0, 0);
    }

    static Quaternion InverseLook(Vector3 direction, Vector3 pole) => Quaternion.Inverse(Quaternion.LookRotation(direction, pole));

    static void SolveTwoBone(Vector3 root, Vector3 target, Vector3 pole, float a, float b, out Vector3 joint, out Vector3 end)
    {
        var to = target - root;
        var d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.001f, (a + b) * 0.998f);
        var dir = to.normalized;
        end = root + dir * d;
        var x = (a * a - b * b + d * d) / (2 * d);
        var y = Mathf.Sqrt(Mathf.Max(0, a * a - x * x));
        joint = root + dir * x + Vector3.ProjectOnPlane(pole, dir).normalized * y;
    }
}
