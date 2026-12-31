using System;
using System.Collections.Generic;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>声1つ分。Mouth は1秒30個の口の開き（0〜1）。</summary>
public sealed record VoiceClip(AudioClip Clip, float[] Mouth)
{
    /// <summary>口の開きの細かさ（個/秒）。Tools/Voice の書き出しと合わせる。</summary>
    const float Rate = 30;

    public float Open(float seconds)
    {
        var at = seconds * Rate;
        var i = (int)at;
        if (at < 0 || i >= Mouth.Length) return 0;
        return Mathf.Lerp(Mouth[i], i + 1 < Mouth.Length ? Mouth[i + 1] : 0, at - i);
    }
}

/// <summary>
/// Tools/Voice の台本から作った声。Resources/Voice に「役-場面-番号」の名前で入っている。
/// 作っていない（取得した直後の）状態でも、声が出ないだけで遊べる。
/// </summary>
public sealed class VoiceBank
{
    const string Folder = "Voice";

    readonly Dictionary<string, List<VoiceClip>> clips = [];
    readonly Dictionary<string, int> last = [];

    public VoiceBank()
    {
        Dictionary<string, float[]> mouths = [];
        if (Resources.Load<TextAsset>(Folder + "/mouth") is { } sheet)
            foreach (var line in sheet.text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cut = line.IndexOf(' ');
                if (cut > 0) mouths[line[..cut]] = Array.ConvertAll(line[(cut + 1)..].TrimEnd().ToCharArray(), static x => (x - 'A') / 25f);
            }
        foreach (var clip in Resources.LoadAll<AudioClip>(Folder))
        {
            var name = clip.name;
            var key = name[..name.LastIndexOf('-')];
            if (!clips.TryGetValue(key, out var list)) clips[key] = list = [];
            list.Add(new(clip, mouths.GetValueOrDefault(name, [])));
            Count++;
        }
    }

    public int Count { get; }
    public bool Has(string key) => clips.ContainsKey(key);

    /// <summary>同じ場面に何通りかあれば、続けて同じ物にならないように選ぶ。無ければ null。</summary>
    public VoiceClip Pick(string key)
    {
        if (!clips.TryGetValue(key, out var list)) return null;
        var i = UnityEngine.Random.Range(0, list.Count);
        if (list.Count > 1 && last.TryGetValue(key, out var before) && before == i) i = (i + 1) % list.Count;
        last[key] = i;
        return list[i];
    }
}
