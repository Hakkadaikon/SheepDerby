using System;
using UnityEngine;

namespace SheepDerby.View.Characters;

/// <summary>体に付ける1枚。肌・髪・服・眼鏡など。</summary>
[Serializable]
public struct RiderPart
{
    public string name;
    public Mesh mesh;
    /// <summary>スマホ用に頂点を減らした形。LightMeshes が作る。</summary>
    public Mesh light;
    public Material material;
    /// <summary>口の中にあり、閉じている間は見えない。</summary>
    public bool inMouth;
}

/// <summary>乗り手1人分の骨格と部品。体型も顔も1人ずつ違うので、部品は使い回さない。</summary>
[Serializable]
public sealed class RiderBody
{
    public float height;
    public string[] boneNames;
    public int[] boneParents;
    public Vector3[] boneHeads;
    public RiderPart[] parts;
}

/// <summary>乗り手の一覧。並びは Roster と同じ。CharacterBuilder が作る。</summary>
public sealed class CharacterCatalog : ScriptableObject
{
    public RiderBody[] riders;
}
