using System;
using SheepDerby.Model.Characters;
using UnityEngine;

namespace SheepDerby.View.Characters;

/// <summary>体型1つ分の骨格と、着せ替えられる部品。並びは Model の enum の値と同じ。</summary>
[Serializable]
public sealed class BodySet
{
    public float height;
    public string[] boneNames;
    public int[] boneParents;
    public Vector3[] boneHeads;
    /// <summary>服から出る肌。TopStyle ごと（服の下の肌は突き抜けの元なので持たない）。</summary>
    public Mesh[] skins;
    /// <summary>TopStyle ごと。</summary>
    public Mesh[] tops;
    /// <summary>HairStyle ごと。</summary>
    public Mesh[] hairs;
    public Mesh inner, eyes, teeth, tongue, brows, pants, shoes, apron, sunglasses, glasses, mustache, headband, necktie;
}

/// <summary>キャラクターの部品一式。CharacterBuilder が作る。</summary>
public sealed class CharacterCatalog : ScriptableObject
{
    public BodySet[] bodies;
    public Material skin, eye, mouth, cloth, apron, hair, shoes, glasses;

    public BodySet this[BodyType body] => bodies[(int)body];
}
