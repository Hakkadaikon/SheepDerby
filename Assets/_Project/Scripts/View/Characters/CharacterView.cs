using System.Collections.Generic;
using SheepDerby.Model.Characters;
using TMPro;
using UnityEngine;

namespace SheepDerby.View.Characters;

/// <summary>Appearance から組み立てたキャラクター1人。羊の子にして使い、乗り方は RidePose で渡す。</summary>
public sealed class CharacterView : MonoBehaviour
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");

    readonly List<(Material Material, Color Base)> materials = [];
    HumanRig rig;
    RiderPoser poser;
    Color flash;
    /// <summary>口を開ける形を持つ部品と、口の中にしかない部品。</summary>
    readonly List<SkinnedMeshRenderer> jaws = [], insides = [];
    float mouth;
    Mesh backText;

    /// <summary>頭のボーン。名札やエフェクトの位置に使う。</summary>
    public Transform Head => rig.Bone(BoneId.Head);
    public Transform Chest => rig.Bone(BoneId.Spine03);

    public static CharacterView Create(CharacterCatalog catalog, Appearance look, Transform parent)
    {
        var view = new GameObject(look.Name).AddComponent<CharacterView>();
        view.transform.SetParent(parent, false);
        view.Build(catalog, look);
        return view;
    }

    void Build(CharacterCatalog catalog, Appearance look)
    {
        var body = catalog[look.Body];
        rig = new GameObject("Rig").AddComponent<HumanRig>();
        rig.transform.SetParent(transform, false);
        // 倍率は rig の親で掛け、rig の回転（転がる・倒れる）と混ざらないようにする
        transform.localScale = Vector3.one * (look.Height / body.height);

        var bones = new Transform[body.boneNames.Length];
        for (var i = 0; i < bones.Length; i++)
        {
            var parent = body.boneParents[i];
            bones[i] = new GameObject(body.boneNames[i]).transform;
            bones[i].SetParent(parent < 0 ? rig.transform : bones[parent], false);
            bones[i].localPosition = parent < 0 ? body.boneHeads[i] : body.boneHeads[i] - body.boneHeads[parent];
        }
        rig.Setup(bones);
        poser = new RiderPoser(rig, transform.localScale.x);

        var top = (int)look.Top;
        Part("Skin", body.skins[top], catalog.skin, look.Skin);
        Part("Eyes", body.eyes, catalog.eye, 0xFFFFFF);
        insides.Add(Part("Teeth", body.teeth, catalog.mouth, 0xF1EADB));
        insides.Add(Part("Tongue", body.tongue, catalog.mouth, 0xA8524E));
        foreach (var x in insides) x.enabled = false;
        Part("Brows", body.brows, catalog.hair, look.HairColor);
        Part("Hair", body.hairs[(int)look.Hair], catalog.hair, look.HairColor);
        Part("Top", body.tops[top], catalog.cloth, look.TopColor);
        // 長ランの下は白いさらし代わりのタンクトップ
        if (look.Top is TopStyle.LongCoat) Part("Inner", body.inner, catalog.cloth, 0xE9E5DC);
        Part("Pants", body.pants, catalog.cloth, look.PantsColor);
        Part("Shoes", body.shoes, catalog.shoes, look.ShoesColor);
        if (look.Apron) Part("Apron", body.apron, catalog.apron, look.ApronColor);
        if (look.Sunglasses) Part("Sunglasses", body.sunglasses, catalog.glasses, 0x0B0B0E);
        if (look.Glasses) Part("Glasses", body.glasses, catalog.glasses, 0x1A1714);
        if (look.Mustache) Part("Mustache", body.mustache, catalog.hair, look.HairColor);
        if (look.Necktie) Part("Necktie", body.necktie, catalog.cloth, look.HeadbandColor);
        if (look.Headband) Part("Headband", body.headband, catalog.cloth, look.HeadbandColor);
        if (look.BackText is { Length: > 0 } text) AddBackText(text, look.TopColor, body.tops[top], bones);

        SkinnedMeshRenderer Part(string part, Mesh mesh, Material source, Rgb color)
        {
            if (mesh == null || mesh.vertexCount == 0) return null;
            var renderer = new GameObject(part).AddComponent<SkinnedMeshRenderer>();
            renderer.transform.SetParent(rig.transform, false);
            var material = new Material(source);
            material.SetColor(BaseColor, new Color32(color.R, color.G, color.B, 255));
            materials.Add((material, material.GetColor(BaseColor)));
            renderer.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.bones = bones;
            renderer.rootBone = rig.Bone(BoneId.Pelvis);
            // どんな姿勢でも入る大きさにして、毎フレームの計算を省く
            renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.8f);
            renderer.gameObject.layer = gameObject.layer;
            if (mesh.blendShapeCount > 0) jaws.Add(renderer);
            return renderer;
        }
    }

    /// <summary>
    /// 背中の刺繍。縦書きの TextMeshPro を1度だけ形にし、上着の背中に貼り付けて布と同じ骨で動かす。
    /// 骨に板を付けるだけだと、前かがみになったとき文字が背中から離れる。
    /// </summary>
    void AddBackText(string text, Rgb cloth, Mesh coat, Transform[] bones)
    {
        const int cells = 4;
        var label = new GameObject("Label").AddComponent<TextMeshPro>();
        label.font = Fonts.Main;
        label.text = string.Join("\n", text.ToCharArray());
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.fontSize = 1;
        label.lineSpacing = -30;
        var dark = cloth.R * 3 + cloth.G * 6 + cloth.B < 1100;
        label.color = dark ? new Color(0.98f, 0.80f, 0.28f) : new Color(0.72f, 0.08f, 0.10f);
        label.ForceMeshUpdate();

        var source = label.mesh;
        Vector3[] at = source.vertices, surface = coat.vertices;
        var tint = source.colors32;
        List<Vector4> uv = [];
        List<Vector2> uv2 = [];
        source.GetUVs(0, uv);
        source.GetUVs(1, uv2);
        var weights = coat.boneWeights;
        var bounds = label.textBounds;
        var top = rig.Rest(BoneId.Spine03).y + 0.285f;
        var scale = 0.36f / Mathf.Max(bounds.size.y, bounds.size.x * 3);

        List<int> back = [];
        for (var i = 0; i < surface.Length; i++)
            if (surface[i].z < -0.01f && Mathf.Abs(surface[i].x) < 0.16f && Mathf.Abs(surface[i].y - top + 0.22f) < 0.30f) back.Add(i);

        List<Vector3> positions = [];
        List<Vector4> uvs = [];
        List<Vector2> uvs2 = [];
        List<Color32> colors = [];
        List<BoneWeight> skin = [];
        List<int> triangles = [];
        for (var c = 0; c < label.textInfo.characterCount; c++)
        {
            var info = label.textInfo.characterInfo[c];
            if (!info.isVisible) continue;
            var v = info.vertexIndex; // 左下, 左上, 右上, 右下
            var start = positions.Count;
            for (var y = 0; y <= cells; y++)
                for (var x = 0; x <= cells; x++)
                {
                    float s = x / (float)cells, t = y / (float)cells;
                    var p = Vector3.Lerp(Vector3.Lerp(at[v], at[v + 3], s), Vector3.Lerp(at[v + 1], at[v + 2], s), t);
                    p = new Vector3((p.x - bounds.center.x) * scale, top + (p.y - bounds.max.y) * scale, 0);
                    var nearest = Nearest(p);
                    // 頂点どうしの間で布に隠れないよう、わずかに浮かせる
                    positions.Add(new Vector3(p.x, p.y, Outermost(p) - 0.007f));
                    skin.Add(weights[nearest]);
                    uvs.Add(Vector4.Lerp(Vector4.Lerp(uv[v], uv[v + 3], s), Vector4.Lerp(uv[v + 1], uv[v + 2], s), t));
                    uvs2.Add(Vector2.Lerp(Vector2.Lerp(uv2[v], uv2[v + 3], s), Vector2.Lerp(uv2[v + 1], uv2[v + 2], s), t));
                    colors.Add(tint[v]);
                    if (x == cells || y == cells) continue;
                    var i = start + y * (cells + 1) + x;
                    triangles.AddRange([i, i + cells + 1, i + 1, i + 1, i + cells + 1, i + cells + 2]);
                }
        }
        backText = new Mesh { name = "BackText" };
        backText.SetVertices(positions);
        backText.SetUVs(0, uvs);
        backText.SetUVs(1, uvs2);
        backText.SetColors(colors);
        backText.SetTriangles(triangles, 0);
        backText.boneWeights = [.. skin];
        backText.bindposes = coat.bindposes;

        var renderer = new GameObject("BackText").AddComponent<SkinnedMeshRenderer>();
        renderer.transform.SetParent(rig.transform, false);
        renderer.sharedMesh = backText;
        renderer.sharedMaterial = label.fontSharedMaterial;
        renderer.bones = bones;
        renderer.rootBone = rig.Bone(BoneId.Pelvis);
        renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.8f);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        label.gameObject.SetActive(false); // Destroy はフレームの終わりなので、先に隠す
        Discard(label.gameObject);

        // 周りで一番外側の布に合わせる
        float Outermost(Vector3 p)
        {
            var z = surface[Nearest(p)].z;
            foreach (var i in back)
                if (Mathf.Abs(surface[i].x - p.x) < 0.022f && Mathf.Abs(surface[i].y - p.y) < 0.022f) z = Mathf.Min(z, surface[i].z);
            return z;
        }

        int Nearest(Vector3 p)
        {
            var (best, distance) = (back[0], float.MaxValue);
            foreach (var i in back)
            {
                float dx = surface[i].x - p.x, dy = surface[i].y - p.y;
                if (dx * dx + dy * dy < distance) (best, distance) = (i, dx * dx + dy * dy);
            }
            return best;
        }
    }

    static void Discard(Object target)
    {
        if (Application.isPlaying) Destroy(target); else DestroyImmediate(target);
    }

    /// <param name="dt">前回からの実時間（秒）</param>
    public void Apply(in RidePose pose, float dt) => poser.Apply(pose, dt);

    /// <summary>口の開き（0〜1）。声の大きさに合わせて毎フレーム渡す。開くのは速く、閉じるのは少し遅い。</summary>
    public void SetMouth(float open, float dt)
    {
        var next = Mathf.Lerp(mouth, open, 1 - Mathf.Exp(-(open > mouth ? 45 : 24) * dt));
        if (next < 0.004f) next = 0;
        if (next == mouth) return;
        mouth = next;
        foreach (var x in jaws) x.SetBlendShapeWeight(0, mouth * 100);
        foreach (var x in insides) x.enabled = mouth > 0; // 閉じている間は描かない
    }
    /// <summary>いまの口の開き。</summary>
    public float Mouth => mouth;

    /// <summary>全身を光らせる。無敵は白、見切りは黄など、状態を伝えるのに使う。</summary>
    /// <param name="tint">元の色を光の色に染める割合。白い服でも光の色が見えるようにする</param>
    public void SetFlash(Color color, float amount, float tint = 0)
    {
        var next = color * amount;
        next.a = tint;
        if (next == flash) return;
        flash = next;
        foreach (var (material, own) in materials)
        {
            material.SetColor(Emission, next);
            material.SetColor(BaseColor, Color.Lerp(own, own * color, tint));
        }
    }

    void OnDestroy()
    {
        foreach (var (material, _) in materials) Discard(material);
        if (backText != null) Discard(backText);
    }
}
