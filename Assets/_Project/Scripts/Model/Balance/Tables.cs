using System;
using System.Collections.Generic;

namespace SheepDerby.Model.Balance;

/// <summary>牧場アイテム。値は CSV と保存に使うので末尾に足す。</summary>
public enum ItemId : byte { None, Hay, Clippers, HayRoll, Bell, Golden, Dog }

/// <summary>乗り手と羊の性能。Roster.All と同じ並び。</summary>
[TableRow]
public sealed partial record RiderRow(int Id, string Name, float Speed, float Accel, float Turn, float Weight);

/// <summary>アイテムの出やすさ。順位の帯ごとの重み。</summary>
[TableRow]
public sealed partial record ItemRow(ItemId Id, string Label, string Help, int Uses, int Lead, int Front, int Middle, int Back, int Last);

/// <summary>CPU の強さ1段階分。</summary>
[TableRow]
public sealed partial record CpuRow(int Level, float Speed, float Drift, float Dodge, int ItemDelay, float Ram, float Wander, float StartDash, float Rubber);

[TableRow]
public sealed partial record RuleRow(string Name, float Value, string Help);

/// <summary>調整表一式。</summary>
public sealed class BalanceSet
{
    readonly RiderRow[] riders;
    readonly ItemRow[] items = new ItemRow[Enum.GetValues(typeof(ItemId)).Length];
    readonly CpuRow[] cpus;
    readonly Dictionary<string, float> rules = [];

    public BalanceSet(string ridersCsv, string itemsCsv, string cpuCsv, string rulesCsv)
    {
        riders = Csv.Read(ridersCsv, "riders", RiderRow.Read);
        foreach (var x in Csv.Read(itemsCsv, "items", ItemRow.Read)) items[(int)x.Id] = x;
        cpus = Csv.Read(cpuCsv, "cpu", CpuRow.Read);
        foreach (var x in Csv.Read(rulesCsv, "rules", RuleRow.Read)) rules[x.Name] = x.Value;
        if (riders.Length != Characters.Roster.All.Length) throw new FormatException($"riders は {Characters.Roster.All.Length} 行にしてください");
        for (var i = 1; i < items.Length; i++) if (items[i] is null) throw new FormatException($"items に {(ItemId)i} がありません");
        if (cpus.Length == 0) throw new FormatException("cpu が空です");
        Rules = new(name => rules.TryGetValue(name, out var v) ? v : throw new FormatException($"rules に「{name}」がありません"));
        var hash = 2166136261u;
        foreach (var text in (ReadOnlySpan<string>)[ridersCsv, itemsCsv, cpuCsv, rulesCsv])
            foreach (var c in text) if (c != '\r') hash = (hash ^ c) * 16777619u;
        Hash = hash;
    }

    /// <summary>対戦相手と同じ調整表を使っているかを確かめる値。</summary>
    public uint Hash { get; }
    public Rules Rules { get; }
    public RiderRow Rider(int id) => riders[id];
    public ItemRow this[ItemId id] => items[(int)id];
    public ReadOnlySpan<ItemRow> Items => items.AsSpan(1);
    public CpuRow Cpu(int level) => cpus[Math.Clamp(level - 1, 0, cpus.Length - 1)];
    public int CpuLevels => cpus.Length;
}
