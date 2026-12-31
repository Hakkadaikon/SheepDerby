using System;
using System.Collections.Generic;
using System.Globalization;

namespace SheepDerby.Model.Balance;

/// <summary>見出しで列を引ける CSV の1行。</summary>
public readonly struct CsvRow(Dictionary<string, int> columns, string[] cells, string where)
{
    public string this[string column] => columns.TryGetValue(column, out var i) && i < cells.Length
        ? cells[i].Trim()
        : throw new FormatException($"{where}: 列「{column}」がありません");
}

/// <summary>調整表。1行目が列名（英字）、2行目が日本語の説明、3行目からデータ。# で始まる行は読み飛ばす。</summary>
public static class Csv
{
    public delegate T RowReader<out T>(in CsvRow row);

    public static T[] Read<T>(string text, string name, RowReader<T> read)
    {
        var lines = text.TrimStart('\uFEFF').Split('\n');
        Dictionary<string, int> columns = [];
        var header = lines[0].TrimEnd('\r').Split(',');
        for (var i = 0; i < header.Length; i++) columns[header[i].Trim()] = i;
        List<T> rows = [];
        for (var i = 2; i < lines.Length; i++)
            if (lines[i].TrimEnd('\r') is { Length: > 0 } line && line[0] != '#')
                rows.Add(read(new CsvRow(columns, line.Split(','), $"{name} {i + 1}行目")));
        return [.. rows];
    }
}

/// <summary>セルの読み取り。TableGenerator が生成したコードから呼ばれる。</summary>
public static class Cell
{
    public static float Float(string s, string column) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : throw Bad(s, column);
    public static int Int(string s, string column) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : throw Bad(s, column);
    public static bool Bool(string s, string column) => s switch { "1" => true, "0" or "" => false, _ => throw Bad(s, column) };
    public static string Text(string s, string column) => s;
    public static T Enum<T>(string s, string column) where T : struct, System.Enum => System.Enum.TryParse<T>(s, out var v) ? v : throw Bad(s, column);
    static FormatException Bad(string s, string column) => new($"「{column}」の値「{s}」を読めません");
}
