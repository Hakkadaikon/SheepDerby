using System.IO;
using SheepDerby.Model.Balance;
using SheepDerby.ViewModel;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>StreamingAssets/Balance の調整表。exe の隣で書き換えられる。ブラウザ版ではゲームの中に入れてある。</summary>
public sealed class BalanceFiles : IBalanceSource
{
    public BalanceSet Balance { get; private set; } = Read();

    /// <summary>読み直す。書き間違いがあれば例外を投げ、元の表はそのまま残る。</summary>
    public BalanceSet Reload() => Balance = Read();

    static BalanceSet Read()
    {
        static string Text(string name) => Web.Is ? Web.Load<TextAsset>(name).text : File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Balance", name + ".csv"));
        return new(Text("riders"), Text("items"), Text("cpu"), Text("rules"));
    }
}
