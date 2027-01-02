using UnityEngine;

namespace SheepDerby.View.Sheep;

/// <summary>羊の骨。左右の対は L, R の順に並べる。</summary>
public enum SheepBone { Hips, Chest, Neck, Head, Jaw, EarL, EarR, Tail, FrontUpperL, FrontUpperR, FrontLowerL, FrontLowerR, FrontHoofL, FrontHoofR, HindUpperL, HindUpperR, HindLowerL, HindLowerR, HindHoofL, HindHoofR, Count }

/// <summary>羊の部品一式。SheepBuilder が作る。</summary>
public sealed class SheepCatalog : ScriptableObject
{
    public Vector3[] boneHeads;
    public int[] boneParents;
    /// <summary>毛の下の体・顔と脚・ひづめ・目・口の中・毛・背中の敷物・首の鈴・角。</summary>
    public Mesh body, face, hooves, eyes, tongue, wool, cloth, bell, horns;
    /// <summary>スマホ用に頂点を減らした形。lightCrowd は走者でない羊の毛。LightMeshes が作る。</summary>
    public Mesh lightBody, lightFace, lightHooves, lightEyes, lightCloth, lightBell, lightHorns, lightWool, lightCrowd;
    public Material skin, dark, eye, woolMaterial, clothMaterial, bellMaterial, horn;
}

/// <summary>作る側と動かす側が共に使う寸法 (m)。原点は足元、+Z が前。</summary>
public static class SheepShape
{
    /// <summary>毛の一番長い所の長さ。</summary>
    public const float Wool = 0.115f;
    /// <summary>毛の層の数。</summary>
    public const int WoolLayers = 13;
    /// <summary>毛を刈った背中の高さと、またがる前後の位置。</summary>
    public const float Back = 1.035f, SeatZ = -0.06f;
    /// <summary>つかむ所。首の後ろの毛。</summary>
    public static readonly Vector3 Grip = new(0.10f, 1.20f, 0.44f);
}
