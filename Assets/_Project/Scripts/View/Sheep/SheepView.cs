using System.Collections.Generic;
using SheepDerby.Model.Characters;
using UnityEngine;

namespace SheepDerby.View.Sheep;

/// <summary>羊の1コマの様子。</summary>
public struct SheepPose
{
    /// <summary>走る速さ (m/s)。後ずさりは負。</summary>
    public float Speed;
    public float Steer;
    /// <summary>空中・頭突き・驚き・喜び。0〜1。</summary>
    public float Air, Ram, Startle, Joy;
    /// <summary>毛の長さ。0 で丸刈り。</summary>
    public float Wool;
    /// <summary>口の開き。</summary>
    public float Bleat;
    public float Golden;
}

/// <summary>羊1匹。駆け足を骨の計算で作り、乗り手の座る所とつかむ所を返す。</summary>
public sealed class SheepView : MonoBehaviour
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Length = Shader.PropertyToID("_Length"), Golden = Shader.PropertyToID("_Golden"), Emission = Shader.PropertyToID("_EmissionColor"), Wind = Shader.PropertyToID("_Sway");

    readonly Transform[] bones = new Transform[(int)SheepBone.Count];
    readonly Quaternion[] turned = new Quaternion[(int)SheepBone.Count];
    readonly Vector3[] at = new Vector3[(int)SheepBone.Count];
    readonly List<(Material Material, Color Base)> tinted = [];
    Vector3[] rest;
    int[] parents;
    Material wool;
    SkinnedMeshRenderer cloth, trunk;
    /// <summary>近くで前から見るときだけ描く、細かい部品。</summary>
    readonly List<Renderer> fine = [], middle = [];
    float stride, wag, seed, wind;
    Color flash;

    public Vector3 Seat { get; private set; }
    public Quaternion SeatRotation { get; private set; } = Quaternion.identity;
    public Vector3 GripL { get; private set; }
    public Vector3 GripR { get; private set; }
    /// <summary>1歩のはずみ。-1〜1。乗り手を揺らすのに使う。</summary>
    public float Bounce { get; private set; }
    /// <summary>このコマで足が着いたか。足音に使う。</summary>
    public bool Stepped { get; private set; }
    public Transform Head => bones[(int)SheepBone.Head];

    /// <param name="crowd">走者ではない羊。スマホでは、より簡単な形で描く</param>
    public static SheepView Create(SheepCatalog catalog, SheepLook look, Transform parent, bool crowd = false)
    {
        var view = new GameObject(look.Name).AddComponent<SheepView>();
        view.transform.SetParent(parent, false);
        view.Build(catalog, look, crowd);
        return view;
    }

    static Color Of(Rgb c) => new Color32(c.R, c.G, c.B, 255);

    void Build(SheepCatalog catalog, SheepLook look, bool crowd)
    {
        (rest, parents, seed) = (catalog.boneHeads, catalog.boneParents, look.Name.Length * 1.7f + look.Wool.R * 0.1f);
        for (var i = 0; i < bones.Length; i++)
        {
            bones[i] = new GameObject(((SheepBone)i).ToString()).transform;
            bones[i].SetParent(parents[i] < 0 ? transform : bones[parents[i]], false);
            bones[i].localPosition = parents[i] < 0 ? rest[i] : rest[i] - rest[parents[i]];
        }
        // 毛の下の肌は、毛の色を薄くした桃色
        var furry = catalog.wool != null; // 牧羊犬は毛の層を持たず、体の色がそのまま見える
        var phone = Web.Phone;
        Mesh Pick(Mesh full, Mesh light) => phone && light != null ? light : full;
        var simple = phone && crowd; // スマホでは、走者でない羊は顔と毛だけにする
        if (!simple) trunk = Part("Body", Pick(catalog.body, catalog.lightBody), catalog.skin, furry ? Color.Lerp(new Color(0.93f, 0.72f, 0.66f), Of(look.Wool), 0.22f) : Of(look.Wool));
        Part("Face", Pick(catalog.face, catalog.lightFace), catalog.skin, Of(look.Face));
        if (!simple)
        {
            middle.Add(Part("Hooves", Pick(catalog.hooves, catalog.lightHooves), catalog.dark, new Color(0.10f, 0.085f, 0.075f)));
            fine.Add(Part("Eyes", Pick(catalog.eyes, catalog.lightEyes), catalog.eye, Color.white));
            fine.Add(Part("Tongue", catalog.tongue, catalog.skin, new Color(0.80f, 0.38f, 0.40f)));
            cloth = Part("Cloth", Pick(catalog.cloth, catalog.lightCloth), catalog.clothMaterial, Of(look.Cloth));
            if (furry) fine.Add(Part("Bell", Pick(catalog.bell, catalog.lightBell), catalog.bellMaterial, catalog.bellMaterial.GetColor(BaseColor)));
        }
        if (look.Horns) middle.Add(Part("Horns", Pick(catalog.horns, catalog.lightHorns), catalog.horn, Color.white));
        if (cloth != null) middle.Add(cloth);
        if (furry) wool = Part("Wool", Pick(catalog.wool, crowd ? catalog.lightCrowd : catalog.lightWool), catalog.woolMaterial, Of(look.Wool)).sharedMaterial;
        if (simple)
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.gameObject.layer = PhoneTuner.NearLayer;
        if (phone) // 影は走者の毛と脚だけで落とす
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (crowd || r.name is not ("Wool" or "Face")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Apply(new() { Wool = 1 }, 0);
    }

    SkinnedMeshRenderer Part(string part, Mesh mesh, Material source, Color color)
    {
        var r = new GameObject(part).AddComponent<SkinnedMeshRenderer>();
        r.transform.SetParent(transform, false);
        var material = new Material(source);
        material.SetColor(BaseColor, color);
        tinted.Add((material, color));
        (r.sharedMesh, r.sharedMaterial, r.bones, r.rootBone) = (mesh, material, bones, bones[0]);
        r.localBounds = new(Vector3.zero, Vector3.one * 3);
        return r;
    }

    void Turn(SheepBone bone, Quaternion local) => Set(bone, local, default);

    void Set(SheepBone bone, Quaternion local, Vector3 offset)
    {
        var (i, p) = ((int)bone, parents[(int)bone]);
        turned[i] = p < 0 ? local : turned[p] * local;
        at[i] = p < 0 ? rest[i] + offset : at[p] + turned[p] * (rest[i] - rest[p] + offset);
        bones[i].localRotation = local;
        if (offset != default || p < 0) bones[i].localPosition = (p < 0 ? rest[i] : rest[i] - rest[p]) + offset;
    }

    public void Apply(in SheepPose p, float dt)
    {
        var speed = Mathf.Abs(p.Speed);
        var run = Mathf.Clamp01((speed - 1.5f) / 9);        // 0=歩き 1=駆け足
        var move = Mathf.Clamp01(speed / 1.2f) * (1 - p.Air);
        // 1周期で進む距離。速いほど歩幅が伸びる。回転は目で追える速さに抑える
        var cycle = Mathf.Lerp(0.9f, 6.2f, Mathf.Clamp01(speed / 24)) + Mathf.Max(0, speed - 24) * 0.17f;
        var before = stride;
        stride = Mathf.Repeat(stride + Mathf.Sign(p.Speed) * speed / cycle * dt, 1);
        Stepped = move > 0.3f && (Crossed(before, stride, 0.08f) || Crossed(before, stride, 0.55f));
        var now = Time.time + seed;
        var turn = Mathf.PI * 2;

        // 胴。駆け足では前後の足で交互に突き上げられ、背中がしなる
        var rock = Mathf.Sin(stride * turn) * run * move;
        Bounce = Mathf.Lerp(Mathf.Sin(stride * turn * 2) * 0.25f, Mathf.Sin(stride * turn + 0.9f), run) * move;
        var breathe = Mathf.Sin(now * 2.1f) * 0.006f;
        var shake = p.Startle * Mathf.Sin(now * 60) * 0.012f;
        var body = new Vector3(shake, Bounce * Mathf.Lerp(0.014f, 0.055f, run) + p.Joy * Mathf.Abs(Mathf.Sin(now * 7)) * 0.16f + breathe * (1 - move), 0);
        var pitch = rock * 7 - p.Air * 9 + p.Ram * 8;
        Set(SheepBone.Hips, Quaternion.Euler(pitch, 0, -p.Steer * 5), body);
        Turn(SheepBone.Chest, Quaternion.Euler(-rock * 5 - p.Ram * 4, p.Steer * 7, 0));
        // 首は体の揺れを打ち消して、顔を前に保つ。頭突きでは低く突き出す
        Turn(SheepBone.Neck, Quaternion.Euler(-rock * 5 + 9 * run + p.Ram * 42 - p.Startle * 26 + breathe * 260 * (1 - move), p.Steer * 13, 0));
        Turn(SheepBone.Head, Quaternion.Euler(-pitch * 0.5f + rock * 4 - 6 * run + p.Ram * 14 + p.Startle * 6 - p.Bleat * 12, p.Steer * 12, Mathf.Sin(now * 0.7f) * 3 * (1 - run)));
        Turn(SheepBone.Jaw, Quaternion.Euler(Mathf.Max(p.Bleat * 24, 0) - 8 + (1 - p.Bleat) * Mathf.Max(0, (1 - move) * Mathf.Max(0, Mathf.Sin(now * 5)) * 5), Mathf.Sin(now * 5 + 1) * (1 - move) * 4, 0));
        wag += dt * Mathf.Lerp(5, 14, run);
        var flap = Mathf.Sin(stride * turn + 2.2f) * run;
        Turn(SheepBone.EarL, Quaternion.Euler(0, run * 34, 12 * run + flap * 20 - p.Startle * 34 + Twitch(now) * 24));
        Turn(SheepBone.EarR, Quaternion.Euler(0, -run * 34, -12 * run - flap * 20 + p.Startle * 34 - Twitch(now + 2.3f) * 24));
        Turn(SheepBone.Tail, Quaternion.Euler(-14 * run + p.Startle * -30, Mathf.Sin(wag) * 22, 0));

        for (var i = 0; i < 2; i++)
        {
            // 歩きは対角の足をそろえ、駆け足は前足どうし・後ろ足どうしを近づける
            Leg(SheepBone.FrontUpperL + i, stride + Mathf.Lerp(i * 0.5f, 0.50f + i * 0.13f, run), run, move, p, true);
            Leg(SheepBone.HindUpperL + i, stride + Mathf.Lerp(0.5f - i * 0.5f, i * 0.10f, run), run, move, p, false);
        }

        // 毛。速いほど後ろへなびく
        wind = Mathf.Lerp(wind, Mathf.Clamp(p.Speed / 24, 0, 1.4f), 1 - Mathf.Exp(-4 * dt));
        if (wool == null) return;
        wool.SetFloat(Length, p.Wool);
        wool.SetFloat(Golden, p.Golden);
        wool.SetFloat(Wind, wind);
        if (cloth != null) cloth.SetBlendShapeWeight(0, (1 - p.Wool) * 100);
        if (trunk != null && Web.Phone) trunk.enabled = p.Wool < 0.97f; // 毛に隠れている間は描かない

        var chest = (int)SheepBone.Chest;
        SeatRotation = Quaternion.Slerp(turned[0], turned[chest], 0.4f);
        Seat = at[0] + turned[0] * (new Vector3(0, SheepShape.Back + SheepShape.Wool * 0.72f * p.Wool, SheepShape.SeatZ) - rest[0]);
        var neck = (int)SheepBone.Neck;
        var shorn = 1 - p.Wool;
        Vector3 Grip(float side) => at[neck] + turned[neck] * (new Vector3(SheepShape.Grip.x * side, SheepShape.Grip.y - shorn * 0.05f, SheepShape.Grip.z) - rest[neck]);
        (GripL, GripR) = (Grip(-1), Grip(1));
    }

    static bool Crossed(float a, float b, float x) => a <= b ? a < x && x <= b : a < x || x <= b;
    /// <summary>ときどき耳をぴくっとさせる。</summary>
    static float Twitch(float t) => Mathf.Repeat(t, 3.7f) is var x && x < 0.3f ? Mathf.Sin(x / 0.3f * Mathf.PI * 3) : 0;

    void Leg(SheepBone upper, float phase, float run, float move, in SheepPose p, bool front)
    {
        SheepBone lower = upper + 2, hoof = upper + 4;
        phase = Mathf.Repeat(phase, 1);
        var ground = Mathf.Lerp(0.62f, 0.40f, run); // 着いている割合
        var reach = Mathf.Lerp(0.15f, 0.40f, run);
        float z, lift, tip;
        if (phase < ground)
        {
            var t = phase / ground;
            (z, lift, tip) = (Mathf.Lerp(reach, -reach, t), 0, Mathf.Max(0, t - 0.75f) * 120);
        }
        else
        {
            var t = (phase - ground) / (1 - ground);
            (z, lift, tip) = (Mathf.Lerp(-reach, reach, t * t * (3 - 2 * t)), Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(0.07f, 0.24f, run), Mathf.Lerp(30, -10, t) + Mathf.Sin(t * Mathf.PI) * 55 * run);
        }
        (z, lift, tip) = (z * move, lift * move, tip * move);
        // 跳んでいる間は、前足を前へ、後ろ足を後ろへ投げ出す
        z = Mathf.Lerp(z, front ? 0.34f : -0.36f, p.Air);
        lift = Mathf.Lerp(lift, front ? 0.26f : 0.18f, p.Air) + p.Startle * 0.02f;
        tip = Mathf.Lerp(tip, 40, p.Air);

        var foot = rest[(int)hoof] + new Vector3(0, lift, z + (front ? 0.02f : -0.02f) * run);
        var parent = parents[(int)upper];
        var root = at[parent] + turned[parent] * (rest[(int)upper] - rest[parent]);
        float a = (rest[(int)lower] - rest[(int)upper]).magnitude, b = (rest[(int)hoof] - rest[(int)lower]).magnitude;
        var to = foot - root;
        var d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.999f);
        var dir = to.normalized;
        var along = (a * a - b * b + d * d) / (2 * d);
        var pole = Vector3.ProjectOnPlane(front ? Vector3.forward : Vector3.back, dir).normalized;
        var joint = root + dir * along + pole * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
        var end = root + dir * d;
        var up = Quaternion.FromToRotation(rest[(int)lower] - rest[(int)upper], joint - root);
        var low = Quaternion.FromToRotation(rest[(int)hoof] - rest[(int)lower], end - joint);
        Turn(upper, Quaternion.Inverse(turned[parent]) * up);
        Turn(lower, Quaternion.Inverse(up) * low);
        Turn(hoof, Quaternion.Inverse(low) * Quaternion.Euler(tip, 0, 0));
    }

    /// <param name="close">目や鈴まで描く</param>
    /// <param name="near">ひづめ・角・敷物まで描く</param>
    public void Detail(bool close, bool near)
    {
        foreach (var x in fine) x.enabled = close;
        foreach (var x in middle) x.enabled = near;
    }

    /// <summary>全身を光らせる。</summary>
    public void SetFlash(Color color, float amount)
    {
        var next = color * amount;
        if (next == flash) return;
        flash = next;
        foreach (var (material, _) in tinted) material.SetColor(Emission, next);
    }

    /// <summary>ゴースト用に、全体を1つの材質で描く。</summary>
    public void Ghost(Material material)
    {
        trunk = null; // 毛を描かないので、体はいつも見せる
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.name is "Wool" or "Tongue") { r.enabled = false; continue; }
            (r.sharedMaterial, r.shadowCastingMode) = (material, UnityEngine.Rendering.ShadowCastingMode.Off);
        }
    }

    void OnDestroy() { foreach (var (material, _) in tinted) if (Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
}
