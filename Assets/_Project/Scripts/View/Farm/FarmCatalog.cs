using UnityEngine;

namespace SheepDerby.View.Farm;

/// <summary>コースの中で動く物や、触ると消える物の原型。PropBuilder が作る。</summary>
public sealed class FarmCatalog : ScriptableObject
{
    public GameObject box, bale, roll, bigRoll, tractor, clippers, hay, bell, fleece;
    public static readonly Model.Characters.SheepLook DogLook = new("牧羊犬", 0x1B1A1C, 0xF4F1EA, false, 0xC92A20);
    public const float DogScale = 0.74f;
    /// <summary>牧羊犬。羊と同じ骨で動く。</summary>
    public Sheep.SheepCatalog dog;
}
