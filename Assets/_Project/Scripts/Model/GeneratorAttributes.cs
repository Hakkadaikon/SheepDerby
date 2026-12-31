using System;

namespace SheepDerby.Model;

// Tools/Generators のソースジェネレーターへの指示。実行時には何もしない

/// <summary>partial record の引数の並びから、CSV の1行を読む Read を生成する。</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class TableRowAttribute : Attribute;

/// <summary>最初の引数（enum）の値ごとに「メソッド名＋値の名前」を呼ぶ中身を生成する。</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DispatchAttribute : Attribute;

/// <summary>enum に、snake_case の名前から変換する「型名Names」を生成する。</summary>
[AttributeUsage(AttributeTargets.Enum)]
public sealed class SnakeCaseNamesAttribute : Attribute;

/// <summary>設定項目の範囲。範囲外の保存値は読み込み時に収める。</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SettingAttribute(double min, double max = double.PositiveInfinity) : Attribute
{
    public double Min => min;
    public double Max => max;
    public bool Frequent { get; init; }
}

/// <summary>設定クラスの [Setting] 項目から、範囲付きのプロパティと読み書きを生成する。</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class GenerateSettingsAttribute(Type settings) : Attribute
{
    public Type Settings => settings;
}
