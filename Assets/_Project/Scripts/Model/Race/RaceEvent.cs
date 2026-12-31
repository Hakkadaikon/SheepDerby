using System.Numerics;

namespace SheepDerby.Model.Race;

public enum RaceEventKind : byte
{
    /// <summary>Value は残りの数（3, 2, 1）。</summary>
    Count,
    Go,
    StartDash,
    /// <summary>早く踏みすぎて出遅れた。</summary>
    StartFail,
    Hop,
    /// <summary>ジャンプ台などから飛んだ。</summary>
    Jump,
    /// <summary>Value は落ちた速さ (0.1m/s)。</summary>
    Land,
    DriftStart,
    /// <summary>Value は溜まった段。</summary>
    DriftLevel,
    /// <summary>Value は BoostKind。</summary>
    Boost,
    /// <summary>Value は当たった強さ。</summary>
    Wall,
    /// <summary>Other とぶつかった。</summary>
    Bump,
    Ram,
    /// <summary>Other に頭突きを当てた。</summary>
    RamHit,
    Box,
    /// <summary>Value は ItemId。</summary>
    ItemGet,
    ItemUse,
    /// <summary>Other のバリカンで毛を刈られた。</summary>
    Shear,
    Spin,
    Startle,
    /// <summary>毛が生えそろった。</summary>
    Regrow,
    /// <summary>無敵で跳ね返した。</summary>
    Block,
    BaleBreak,
    MoverHit,
    MudIn,
    /// <summary>牧羊犬がすぐ後ろに迫った。</summary>
    DogNear,
    /// <summary>Other を抜いた。Value は新しい順位。</summary>
    Overtake,
    /// <summary>Value は次の周。</summary>
    Lap,
    /// <summary>Value は順位。</summary>
    Finish,
    End,
}

public enum BoostKind : byte { Drift1, Drift2, Drift3, Hay, Clover, Slip, Start }

/// <summary>計算の中で起きたこと。見せるための通知で、これを受けて結果を変えてはいけない。</summary>
public readonly record struct RaceEvent(RaceEventKind Kind, int Racer, int Other, int Value, Vector3 Position);
