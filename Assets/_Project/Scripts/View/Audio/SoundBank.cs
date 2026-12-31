using System;
using System.Collections.Generic;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>
/// 効果音ラボの素材を、ゲームで鳴らせる形に整える。
/// 素材ごとに頭の無音と音の大きさが違うので、当たった瞬間に鳴り、同じくらいの大きさで聞こえるようにそろえる。
/// </summary>
sealed class SoundBank
{
    /// <summary>素材の置き場所（Resources の中）。再配布できないので Git には入れない。</summary>
    const string Folder = "Sfx/";
    const float Loudness = 0.3f, Peak = 0.95f;

    readonly List<string> missing = [];

    /// <summary>足りない素材の名前。</summary>
    public IReadOnlyList<string> Missing => missing;

    /// <summary>その素材が置いてあるか。</summary>
    public bool Has(string name)
    {
        var clip = Resources.Load<AudioClip>(Folder + name);
        return clip != null;
    }

    /// <summary>あれば first、無ければ second。</summary>
    public AudioClip Or(string first, string second) => Whole(Has(first) ? first : second);

    /// <summary>打撃など。振りかぶりの風切り音を落とし、大きく鳴り始める所を頭にする。</summary>
    public AudioClip Hit(string name) => Make(name, 0.35f);

    /// <summary>頭と末尾の無音だけを落とす。</summary>
    public AudioClip Whole(string name) => Make(name, 0.04f);

    /// <summary>一部分だけを使う。</summary>
    public AudioClip Cut(string name, float from, float seconds) => Make(name, 0.2f, from, seconds);

    /// <summary>つなぎ目が目立たないように、終わりと頭を重ねて繰り返せるようにする。</summary>
    public AudioClip Loop(string name, float overlap)
    {
        if (Read(name) is not var (data, rate)) return Silence(name);
        var n = Mathf.Min((int)(overlap * rate), data.Length / 3);
        var loop = data[..^n];
        for (var i = 0; i < n; i++)
        {
            var t = i / (float)n * Mathf.PI / 2;
            loop[i] = data[i] * Mathf.Sin(t) + data[loop.Length + i] * Mathf.Cos(t);
        }
        return Create(name + "-loop", loop, rate);
    }

    AudioClip Make(string name, float threshold, float from = 0, float seconds = 0)
    {
        if (Read(name) is not var (data, rate)) return Silence(name);
        if (seconds > 0)
        {
            var at = Mathf.Min((int)(from * rate), data.Length - 1);
            data = data[at..Mathf.Min(at + (int)(seconds * rate), data.Length)];
        }
        var window = Mathf.Max(1, rate / 200);
        var levels = new float[data.Length / window + 1];
        for (var i = 0; i < data.Length; i++) levels[i / window] += data[i] * data[i] / window;
        var top = Mathf.Sqrt(Mathf.Max(levels));
        var first = Array.FindIndex(levels, x => Mathf.Sqrt(x) >= top * threshold);
        var last = Array.FindLastIndex(levels, x => Mathf.Sqrt(x) >= top * 0.01f);
        if (first < 0) return Silence(name);
        data = data[(Mathf.Max(0, first - 1) * window)..Mathf.Min((last + 1) * window, data.Length)];

        // 切った所でプツッと鳴らないようにする
        int rise = Mathf.Min(rate / 1000, data.Length), fall = Mathf.Min(rate / 60, data.Length);
        for (var i = 0; i < rise; i++) data[i] *= i / (float)rise;
        for (var i = 0; i < fall; i++) data[^(i + 1)] *= i / (float)fall;
        return Create(seconds > 0 ? $"{name}@{from:0.00}" : name, data, rate);
    }

    (float[] Data, int Rate)? Read(string name)
    {
        var source = Resources.Load<AudioClip>(Folder + name);
        if (source == null) { if (!missing.Contains(name)) missing.Add(name); return null; }
        var all = new float[source.samples * source.channels];
        if (!source.GetData(all, 0)) { missing.Add(name); return null; }
        var (channels, rate) = (source.channels, source.frequency);
        var mono = all;
        if (channels > 1)
        {
            mono = new float[all.Length / channels];
            for (var i = 0; i < all.Length; i++) mono[i / channels] += all[i] / channels;
        }
        Resources.UnloadAsset(source);
        return (mono, rate);
    }

    /// <summary>いちばん大きい 50ms の大きさをそろえる。割れるほどは上げない。</summary>
    static AudioClip Create(string name, float[] data, int rate)
    {
        float peak = 0, sum = 0, loud = 0;
        var window = Mathf.Min(rate / 20, data.Length);
        for (var i = 0; i < data.Length; i++)
        {
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            sum += data[i] * data[i];
            if (i >= window) sum -= data[i - window] * data[i - window];
            loud = Mathf.Max(loud, sum);
        }
        var gain = peak <= 0 ? 0 : Mathf.Min(Loudness / Mathf.Sqrt(Mathf.Max(loud / window, 1e-9f)), Peak / peak);
        for (var i = 0; i < data.Length; i++) data[i] *= gain;
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Silence(string name) => AudioClip.Create(name, 1, 1, 44100, false);
}
