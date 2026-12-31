using System;
using SheepDerby.ViewModel;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>左右で値を変える行の中身。少ない選択肢は並んだボタン、連続した値はつまみの付いた棒で見せる。</summary>
/// <param name="Count">選べる段階の数</param>
/// <param name="Label">段階の番号から、見せる文字</param>
public sealed record Choice(int Count, Func<int> Get, Action<int> Set, Func<int, string> Label, bool Slider = false)
{
    /// <summary>範囲の整数を、並んだボタンで選ぶ。</summary>
    public static Choice Of(SettingProperty<int> x) =>
        new(x.Max - x.Min + 1, () => x.Value - x.Min, i => x.Set(x.Min + i), i => (x.Min + i).ToString());

    /// <summary>0〜100% を 10% ずつ動かす。</summary>
    public static Choice Percent(SettingProperty<float> x) =>
        new(11, () => Mathf.RoundToInt(x.Value * 10), i => x.Set(Mathf.Clamp(i, 0, 10) / 10f), static i => (i * 10).ToString(), true);
}
