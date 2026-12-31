using System.Numerics;
using MemoryPack;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;

namespace SheepDerby.Model.Race;

public enum RacePhase : byte { Countdown, Racing, Finished }

/// <summary>走者1組の状態。値だけを持つので、そのまま写して保存できる。</summary>
public struct Racer
{
    /// <summary>Roster.All の番号。</summary>
    public int Rider;
    public Vector3 Position;
    /// <summary>体当たりで押された横滑り (m/s)。</summary>
    public Vector3 Push;
    public float Yaw, Speed, VerticalSpeed, Steer;
    /// <summary>道のりと、中心から右へのずれ。</summary>
    public float S, Side;
    /// <summary>周回。スタートラインを越えるまで 0。</summary>
    public int Lap;
    public int Rank, FinishTick, LapTick, BestLap;
    /// <summary>最後に誰かとぶつかった時刻。</summary>
    public int BumpTick;
    public bool Air, InMud;
    public sbyte DriftDir;
    public int DriftCharge, DriftLevel;
    public int Boost;
    public float Stamina;
    public int RamTicks, RamWait;
    /// <summary>今の頭突きで、もう当てた相手。</summary>
    public byte RamHits;
    public int Spin, Stumble, Startle, Shorn, Golden, Invuln, Slip;
    public ItemId Item;
    public int Uses, Roulette;
    /// <summary>合図までに踏み続けている時間。</summary>
    public int Revving;
    public Buttons Before;

    public readonly bool Finished => FinishTick > 0;
    /// <summary>自分では動けない。</summary>
    public readonly bool Helpless => Spin > 0 || Stumble > 0;
    public readonly bool Drifting => DriftDir != 0;
    public readonly bool Ramming => RamTicks > 0;
}

public enum ShotKind : byte { None, Clippers, HayRoll, Dog }

/// <summary>飛んだり転がったりしている物。</summary>
public struct Shot
{
    public ShotKind Kind;
    public int Owner, Target, Life, Age;
    public float S, Side, Yaw;
    public Vector3 Position;
}

/// <summary>レースのすべて。同じ状態と同じ操作からは、必ず同じ次の状態になる。</summary>
[MemoryPackable]
public sealed partial class RaceState
{
    public int Tick { get; set; }
    public uint Seed { get; set; }
    public RacePhase Phase { get; set; }
    public int PhaseTick { get; set; }
    /// <summary>ゴールした数。</summary>
    public int Finishers { get; set; }
    public Racer[] Racers { get; set; } = [];
    public Shot[] Shots { get; set; } = [];
    /// <summary>箱と干し草が戻るまでの残り時間。0 なら有る。</summary>
    public int[] Boxes { get; set; } = [];
    public int[] Bales { get; set; } = [];

    /// <summary>合図のあった時刻。</summary>
    public int StartTick { get; set; }

    /// <summary>合図からの時間（フレーム）。</summary>
    [MemoryPackIgnore] public int RaceTick => Phase is RacePhase.Countdown ? 0 : Tick - StartTick;
}

/// <summary>1回のレースの組み合わせ。</summary>
/// <param name="Riders">スタートの並び順の乗り手</param>
/// <param name="Player">最高速をおまけする、手元の人の番号。いなければ -1</param>
public sealed record RaceConfig(CourseId Course, int[] Riders, int Laps, uint Seed, bool TimeAttack = false, int Player = -1);
