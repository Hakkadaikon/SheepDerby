using System.Collections.Generic;
using MessagePipe;
using R3;
using SheepDerby.Model.Race;
using SheepDerby.ViewModel;
using UnityEngine;
using VContainer;

namespace SheepDerby.View;

/// <summary>
/// 実況と乗り手の声、羊の鳴き声。実況の口は1つ、乗り手は1人に1つ。
/// 大勢が一度に話すと聞き取れないので、離れた人の声と、続けざまの声は間引く。
/// </summary>
public sealed class Voices : MonoBehaviour
{
    const int MaxRacers = 4;
    /// <summary>自分以外の声は、この間隔（秒）より続けて出さない。</summary>
    const float OthersInterval = 1.6f, SameInterval = 2.4f;

    sealed class Speaker { public AudioSource Source; public VoiceClip Clip; public float Quiet; }

    readonly Speaker[] riders = new Speaker[MaxRacers];
    readonly Queue<(VoiceClip Clip, float Until)> waiting = [];
    AudioSource narrator, cry;
    VoiceBank bank;
    RaceDriver driver;
    AppFlowViewModel flow;
    float othersQuiet, cryAt;

    internal int Count => bank.Count;
    /// <summary>話した回数。自動確認で、声が出たかを見るのに使う。</summary>
    internal int Said { get; private set; }

    [Inject]
    public void Construct(SettingsViewModel settings, AppFlowViewModel flow, CueViewModel cues, ISubscriber<RaceEvent> events)
    {
        this.flow = flow;
        bank = new();
        narrator = Source("Narrator", 0);
        cry = Source("Cry", 1);
        for (var i = 0; i < riders.Length; i++) riders[i] = new() { Source = Source("Rider", 1) };
        settings.VoiceVolume.Subscribe(this, static (x, self) =>
        {
            (self.narrator.volume, self.cry.volume) = (x, x * 0.8f);
            foreach (var r in self.riders) r.Source.volume = x;
        }).AddTo(this);
        cues.Spoken.Subscribe(this, static (x, self) => self.Say(x)).AddTo(this);
        events.Subscribe(e => On(e)).AddTo(this);
        // 画面が変わったら、前の場面の声は打ち切る。一時停止では止めるだけ
        flow.Screen.Pairwise().Subscribe(this, static (x, self) =>
        {
            if (x.Current is AppScreen.Pause) { self.Pause(true); return; }
            if (x.Previous is AppScreen.Pause && x.Current is AppScreen.Race) { self.Pause(false); return; }
            self.StopAll();
        }).AddTo(this);
    }

    AudioSource Source(string label, float spatial)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        // 効果音の大きさとは別に決められるようにする
        (s.playOnAwake, s.spatialBlend, s.ignoreListenerVolume, s.priority, s.dopplerLevel) = (false, spatial, true, 10, 0);
        (s.rolloffMode, s.minDistance, s.maxDistance) = (AudioRolloffMode.Linear, 7, 45);
        return s;
    }

    void Pause(bool on)
    {
        foreach (var r in riders) if (on) r.Source.Pause(); else r.Source.UnPause();
        if (on) narrator.Pause(); else narrator.UnPause();
    }

    void StopAll()
    {
        waiting.Clear();
        narrator.Stop();
        cry.Stop();
        foreach (var r in riders) { r.Source.Stop(); r.Clip = null; r.Quiet = 0; }
    }

    void Say(Cue cue)
    {
        var now = Time.unscaledTime;
        if (bank.Pick((cue.Who < 0 ? "an" : "c" + cue.Who) + "-" + cue.Scene) is not { } clip) return;
        if (cue.Racer < 0)
        {
            // 実況。割り込みでなければ、いまの言葉が終わるのを少しだけ待つ
            if (cue.Force) { narrator.Stop(); waiting.Clear(); }
            else if (narrator.isPlaying && waiting.Count > 0) return;
            waiting.Enqueue((clip, now + 1.5f + (cue.Force ? 9 : 0)));
            return;
        }
        var mine = flow.Session.Value is { } s && s.LocalPlayer == cue.Racer;
        var r = riders[cue.Racer];
        if (!cue.Force && (r.Source.isPlaying || now < r.Quiet || !mine && now < othersQuiet)) return;
        if (!mine && (r.Source.transform.position - Ear).sqrMagnitude > 34 * 34) return;
        (r.Source.clip, r.Clip, r.Quiet) = (clip.Clip, clip, now + clip.Clip.length + SameInterval);
        r.Source.Play();
        if (!mine) othersQuiet = now + OthersInterval;
        Said++;
    }

    void On(in RaceEvent e)
    {
        var scene = e.Kind switch
        {
            RaceEventKind.Spin or RaceEventKind.Shear or RaceEventKind.Startle => "sh-hurt",
            RaceEventKind.Jump or RaceEventKind.Ram or RaceEventKind.Bump => "sh-cry",
            _ => null,
        };
        if (scene is null || Time.unscaledTime < cryAt || bank.Pick(scene) is not { } clip) return;
        cry.transform.position = e.Position.ToUnity();
        cry.pitch = Random.Range(0.92f, 1.12f);
        cry.PlayOneShot(clip.Clip);
        cryAt = Time.unscaledTime + 1.8f;
    }

    static Vector3 Ear => Camera.main is { } c && c != null ? c.transform.position : default;

    /// <summary>声の出どころを、乗り手の頭に合わせる。</summary>
    public void Follow(RaceDriver from)
    {
        driver = from;
        for (var i = 0; i < driver.Racers.Count; i++) riders[i].Source.transform.position = driver.Racers[i].Mouth;
    }

    /// <summary>その走者の口の開き。</summary>
    public float Mouth(int racer) => riders[racer] is { Clip: { } clip, Source: { isPlaying: true } s } ? clip.Open(s.time) : 0;

    void Update()
    {
        if (narrator == null || narrator.isPlaying || waiting.Count == 0 || flow.Screen.Value is AppScreen.Pause) return;
        var (clip, until) = waiting.Dequeue();
        if (Time.unscaledTime > until) return;
        narrator.clip = clip.Clip;
        narrator.Play();
        Said++;
    }
}
