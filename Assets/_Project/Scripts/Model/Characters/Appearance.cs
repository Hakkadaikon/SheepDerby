using MemoryPack;

namespace SheepDerby.Model.Characters;

public enum BodyType : byte { Slim, Normal, Heavy }
/// <summary>髪型。CharacterCatalog の並びと同じ。値は末尾に足す。</summary>
public enum HairStyle : byte { Buzz, Short, Pompadour, Mohawk, Long, Barcode, Horseshoe }
public enum TopStyle : byte { TShirt, LongCoat, Tank }

/// <summary>0xRRGGBB の色。Unity の型を使わず、そのまま保存・送信できる。</summary>
[MemoryPackable]
public readonly partial record struct Rgb(byte R, byte G, byte B)
{
    public static implicit operator Rgb(int hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
}

/// <summary>乗り手の見た目。速さには影響しない（性能は riders.csv）。</summary>
public sealed record Appearance(
    string Name, BodyType Body, float Height, Rgb Skin,
    HairStyle Hair, Rgb HairColor,
    TopStyle Top, Rgb TopColor, Rgb PantsColor, Rgb ShoesColor,
    bool Apron = false, Rgb ApronColor = default, bool Sunglasses = false, string BackText = "",
    bool Glasses = false, bool Mustache = false, bool Headband = false, Rgb HeadbandColor = default, bool Necktie = false);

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
            new("部長", BodyType.Normal, 1.70f, 0xE0B08E, HairStyle.Barcode, 0x231E1B, TopStyle.LongCoat, 0x3A4152, 0x3A4152, 0x1C1614, Glasses: true, HeadbandColor: 0xB3202C, Necktie: true),
            new("ウール係長", 0xF1EBDD, 0x2B2523, true, 0x24407A)),
        new("牧場主", "この道三十年、羊のことなら任せろ",
            new("牧場主", BodyType.Heavy, 1.74f, 0xC98E68, HairStyle.Horseshoe, 0x6B625A, TopStyle.TShirt, 0xA8452F, 0x3C5273, 0x4A3322, Mustache: true),
            new("メリーさん", 0xFBF7EC, 0xE9D9C6, false, 0xA8452F)),
        new("元ヤン", "昔は単車、いまは羊だ",
            new("元ヤン", BodyType.Slim, 1.76f, 0xD9A47F, HairStyle.Pompadour, 0x2A1D16, TopStyle.LongCoat, 0x1B1B22, 0x1B1B22, 0xE8E8E8, BackText: "羊上等"),
            new("黒羊のゴロー", 0x35302F, 0x171314, true, 0x7A1FA0)),
        new("体育教師", "声が小さい！　もう一周！",
            new("体育教師", BodyType.Normal, 1.78f, 0xC98A62, HairStyle.Buzz, 0x1A1615, TopStyle.TShirt, 0xD6263A, 0x20262E, 0xF0F0F0, Headband: true, HeadbandColor: 0xF4F2EC),
            new("スパルタ号", 0xEFE6D2, 0x5B4334, true, 0xD6263A)),
        new("ラーメン屋", "のびる前に、ゴールする",
            new("ラーメン屋", BodyType.Heavy, 1.68f, 0xDFA680, HairStyle.Buzz, 0x2B2421, TopStyle.TShirt, 0x1F1F22, 0x26262B, 0xE9E9E2, Apron: true, ApronColor: 0x26262B, Mustache: true, Headband: true, HeadbandColor: 0xF4F2EC),
            new("チャーシュー", 0xE8D2A6, 0xC9A27E, false, 0xE0A526)),
        new("ロックおじさん", "ファンは、まだ三人いる",
            new("ロックおじさん", BodyType.Slim, 1.82f, 0xE3B493, HairStyle.Long, 0xA9A39A, TopStyle.Tank, 0x141416, 0x2A2C33, 0x101010, Sunglasses: true, Mustache: true),
            new("ヘビーウール", 0xC9C4BC, 0x201C1D, true, 0x111113)),
        new("八百屋の大将", "羊もキャベツも、鮮度が命",
            new("八百屋", BodyType.Normal, 1.66f, 0xD59A72, HairStyle.Short, 0x4A4440, TopStyle.TShirt, 0xF2F0EA, 0x35507A, 0x2E5B34, Apron: true, ApronColor: 0x2E7A3C, Headband: true, HeadbandColor: 0x2F5BA8),
            new("レタス丸", 0xF6F3E6, 0x3A302B, false, 0x2E7A3C)),
        new("トラック野郎", "積み荷は、男のロマンだ",
            new("トラック野郎", BodyType.Heavy, 1.80f, 0xB97F5A, HairStyle.Horseshoe, 0x1E1A18, TopStyle.Tank, 0xF0EDE4, 0x5A6B45, 0x3B2A1E, Sunglasses: true, Headband: true, HeadbandColor: 0xD6263A),
            new("デコトラ丸", 0xF3E3E0, 0x4A3A36, true, 0x2F5BE8)),
    ];
}
