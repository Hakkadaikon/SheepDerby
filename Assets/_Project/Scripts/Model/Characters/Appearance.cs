using MemoryPack;

namespace SheepDerby.Model.Characters;

public enum BodyType : byte { Slim, Normal, Heavy }
/// <summary>髪型。値は末尾に足す。Crop は短い髪、Swept は横へ流した髪、Thin は流した髪が薄くなったもの。</summary>
public enum HairStyle : byte { Buzz, Short, Pompadour, Mohawk, Long, Barcode, Horseshoe, Crop, Swept, Thin }
/// <summary>服の上下の組。値は末尾に足す。</summary>
public enum TopStyle : byte { TShirt, LongCoat, Tank, Suit, Overalls, Jacket, Polo, Sweater, WorkShirt }
/// <summary>かぶる物。値は末尾に足す。</summary>
public enum HatStyle : byte { None, Straw, Cap }

/// <summary>0xRRGGBB の色。Unity の型を使わず、そのまま保存・送信できる。</summary>
[MemoryPackable]
public readonly partial record struct Rgb(byte R, byte G, byte B)
{
    public static implicit operator Rgb(int hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
}

/// <summary>乗り手の見た目。速さには影響しない（性能は riders.csv）。顔立ちと体つきは CharacterBuilder が決める。</summary>
/// <param name="Stubble">無精ひげの濃さ（0〜1）</param>
/// <param name="Grey">白髪の割合（0〜1）</param>
public sealed record Appearance(
    string Name, BodyType Body, float Height, Rgb Skin,
    HairStyle Hair, Rgb HairColor,
    TopStyle Top, Rgb TopColor, Rgb PantsColor, Rgb ShoesColor,
    bool Apron = false, Rgb ApronColor = default, bool Sunglasses = false, string BackText = "",
    bool Glasses = false, bool Mustache = false, bool Headband = false, Rgb HeadbandColor = default, bool Necktie = false,
    HatStyle Hat = HatStyle.None, Rgb HatColor = default, float Stubble = 0, float Grey = 0);

/// <summary>羊の見た目。</summary>
public sealed record SheepLook(string Name, Rgb Wool, Rgb Face, bool Horns, Rgb Cloth);

/// <summary>乗り手と羊の1組。</summary>
/// <param name="Title">肩書き</param>
/// <param name="Catch">選ぶ画面に出すひとこと</param>
public sealed record Entry(string Title, string Catch, Appearance Rider, SheepLook Sheep);

public static class Roster
{
    /// <summary>並びは riders.csv と声（c0, c1, …）の番号と同じ。</summary>
    public static readonly Entry[] All =
    [
        new("営業部長", "接待で鍛えた足腰、とくと見よ",
            new("部長", BodyType.Normal, 1.70f, 0xD9AC8C, HairStyle.Thin, 0x2A2522, TopStyle.Suit, 0x2C3444, 0x2C3444, 0x1C1614, Glasses: true, Necktie: true, Stubble: 0.12f, Grey: 0.45f),
            new("ウール係長", 0xF1EBDD, 0x2B2523, true, 0x24407A)),
        new("牧場主", "この道三十年、羊のことなら任せろ",
            new("牧場主", BodyType.Heavy, 1.74f, 0xBE8460, HairStyle.Horseshoe, 0x8C857C, TopStyle.Overalls, 0x9A4A38, 0x47617F, 0x5A3E28, Mustache: true, Hat: HatStyle.Straw, HatColor: 0xD8BC82, Stubble: 0.55f, Grey: 0.7f),
            new("メリーさん", 0xFBF7EC, 0xE9D9C6, false, 0xA8452F)),
        new("八百屋の大将", "羊もキャベツも、鮮度が命",
            new("八百屋", BodyType.Normal, 1.66f, 0xC78E69, HairStyle.Crop, 0x3B3531, TopStyle.TShirt, 0xE8E6DF, 0x3E5F8C, 0x3C4A3C, Apron: true, ApronColor: 0x2A5E38, Hat: HatStyle.Cap, HatColor: 0x2B4A72, Stubble: 0.25f, Grey: 0.5f),
            new("レタス丸", 0xF6F3E6, 0x3A302B, false, 0x2E7A3C)),
        new("トラック野郎", "積み荷は、男のロマンだ",
            new("トラック野郎", BodyType.Heavy, 1.80f, 0xAF7855, HairStyle.Crop, 0x211C19, TopStyle.Sweater, 0x2F3E52, 0x5A5540, 0x3B2A1E, Sunglasses: true, Stubble: 0.9f, Grey: 0.1f),
            new("デコトラ丸", 0xF3E3E0, 0x4A3A36, true, 0x2F5BE8)),
    ];
}
