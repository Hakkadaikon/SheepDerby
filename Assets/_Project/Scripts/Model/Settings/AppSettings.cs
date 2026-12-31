using System;
using MemoryPack;

namespace SheepDerby.Model.Settings;

/// <summary>
/// 保存する設定。項目は末尾に足すだけにし、足すときは [SuppressDefaultInitialization] を付ける。
/// [Setting] を付けた項目は、画面用のプロパティ・範囲・読み書きが SettingsViewModel に自動で生える。
/// </summary>
[MemoryPackable]
public sealed partial class AppSettings
{
    [Setting(0, 1)] public float SfxVolume { get; set; } = 0.7f;
    [Setting(0, 1)] public float VoiceVolume { get; set; } = 0.9f;
    [Setting(0, 1)] public float CameraShake { get; set; } = 1;
    [Setting(1, 5)] public int CpuLevel { get; set; } = 3;
    [Setting(2, 8)] public int Racers { get; set; } = 8;
    [Setting(1, 5)] public int Laps { get; set; } = 3;
    /// <summary>Roster.All の番号。</summary>
    [Setting(0, 7)] public int Rider { get; set; }
    /// <summary>CourseId の値。</summary>
    [Setting(0, 2)] public int Course { get; set; }
}

/// <summary>タイムアタックの記録。</summary>
[MemoryPackable]
public sealed partial class Record
{
    public int Course { get; set; }
    public int Rider { get; set; }
    /// <summary>合計と、いちばん速い周 (フレーム)。</summary>
    public int Total { get; set; }
    public int BestLap { get; set; }
    /// <summary>1フレームごとの操作。同じ計算をもう一度行えば、同じ走りになる。</summary>
    public short[] Inputs { get; set; } = Array.Empty<short>();
    /// <summary>記録したときの調整表。違う表では同じ走りにならない。</summary>
    public uint BalanceHash { get; set; }
}

[MemoryPackable]
public sealed partial class Records
{
    public Record[] Items { get; set; } = Array.Empty<Record>();
}
