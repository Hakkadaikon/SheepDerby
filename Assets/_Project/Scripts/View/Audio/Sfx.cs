using System;
using MessagePipe;
using R3;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Race;
using SheepDerby.ViewModel;
using UnityEngine;
using VContainer;

namespace SheepDerby.View;

public enum UiSound : byte { Move, Submit, Cancel, Win, Lose }

/// <summary>
/// 効果音。素材は効果音ラボの物で、起動時に頭出しと大きさをそろえる。
/// 羊や馬の音など、まだ置いていない素材は近い音で代える。置けば次の起動から自動で使う。
/// </summary>
public sealed class Sfx : MonoBehaviour
{
    /// <summary>値が大きいほど優先。声の数が足りないときは小さい物から止める。</summary>
    enum Priority : byte { Step, Small, Item, Hit, Big }

    sealed class Voice { public AudioSource Source; public Priority Priority; public float Until; }

    readonly Voice[] pool = new Voice[24];
    AudioSource ui, wind, skid;
    AudioClip[] steps;
    AudioClip tick, submit, cancel, win, lose, count, go, end, hop, land, spark, dash, wall, bump, ram, ramHit, box, roulette, get, clippers, shear, spin, bell, startle, regrow, golden, block, bale, mover, mud, bark, roll, overtake, lap, goal, bleat;
    int step;

    /// <summary>この画面で操作している走者。自分の音は大きく聞かせる。</summary>
    public int Listener { get; set; } = -1;
    /// <summary>代わりの無い素材で、置かれていない物。空ならそろっている。</summary>
    internal string[] Missing { get; private set; } = [];

    [Inject]
    public void Construct(SettingsViewModel settings, ISubscriber<RaceEvent> events)
    {
        Load();
        for (var i = 0; i < pool.Length; i++) pool[i] = new() { Source = Source("Voice", 1) };
        ui = Source("Ui", 0);
        (wind, skid) = (Loop("Wind", windClip), Loop("Skid", skidClip));
        settings.SfxVolume.Subscribe(static x => AudioListener.volume = x).AddTo(this);
        events.Subscribe(e => On(e)).AddTo(this);
    }

    AudioClip windClip, skidClip;

    AudioSource Loop(string label, AudioClip clip)
    {
        var s = Source(label, 0);
        (s.clip, s.loop, s.volume) = (clip, true, 0);
        s.Play();
        return s;
    }

    AudioSource Source(string label, float spatial)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        (s.playOnAwake, s.spatialBlend, s.dopplerLevel, s.rolloffMode, s.minDistance, s.maxDistance) = (false, spatial, 0, AudioRolloffMode.Linear, 6, 48);
        s.spread = 60;
        return s;
    }

    void Load()
    {
        var s = new SoundBank();
        (tick, submit, cancel, win, lose) = (s.Whole("cursor8"), s.Whole("decision7"), s.Whole("cancel1"), s.Whole("trumpet1"), s.Whole("stupid2"));
        (count, go, end) = (s.Hit("hyoushigi1"), s.Hit("gong-played1"), s.Hit("gong-played2"));
        // ひづめの音。馬の走る音があれば1歩ずつ切り出し、無ければ人の走る音を低くして使う
        var hoof = s.Has("horse-dash1") ? "horse-dash1" : "dash-school1";
        steps = Array.ConvertAll(new[] { 0.26f, 0.48f, 0.74f, 0.98f, 1.22f, 1.46f }, x => s.Cut(hoof, x, 0.2f));
        (hop, land, spark, dash) = (s.Whole("rubbing-clothes-kick2"), s.Hit("real-down1"), s.Whole("shakin2"), s.Whole("missile1"));
        (wall, bump, ram, ramHit) = (s.Hit("stick-fall1"), s.Hit("futon-dive1"), s.Whole("punch-real-swing1"), s.Hit("punch-heavy2"));
        (box, roulette, get) = (s.Hit("firewood-break1"), s.Whole("cursor8"), s.Whole("gauge-recovery3"));
        (clippers, shear, spin) = (s.Whole("knife-throw1"), s.Whole("sword-gesture2"), s.Hit("best-step-into1"));
        (bell, startle, regrow, golden, block) = (s.Whole("bicycle-bell1"), s.Hit("kick-middle1"), s.Whole("setup1"), s.Whole("trumpet1"), s.Hit("iron-plate2"));
        (bale, mover, mud) = (s.Hit("building-collapse-little1"), s.Hit("machine-hard-hit2"), s.Hit("sprinkle-water1"));
        (roll, overtake, lap, goal) = (s.Whole("shoulder-throw1"), s.Whole("sword-gesture1"), s.Whole("gauge-recovery3"), s.Hit("ko1"));
        bark = s.Or("dog1", "grap1");
        bleat = s.Has("sheep-cry1") ? s.Whole("sheep-cry1") : null; // 無ければ、録った声の「めぇ」だけを使う
        skidClip = s.Loop("rubbing-clothes-punch1", 0.1f);
        windClip = s.Has("wind1") ? s.Loop("wind1", 1.5f) : Breeze();
        Missing = [.. s.Missing];
        if (Missing.Length > 0) Debug.LogWarning($"[SD] 効果音の素材が {Missing.Length} 個ありません。README の「効果音」の手順で置いてください: {string.Join(", ", Missing)}");
    }

    /// <summary>風を切る音。雑音をこもらせて作る。</summary>
    static AudioClip Breeze()
    {
        const int rate = 44100, seconds = 4;
        var random = new System.Random(7);
        var data = new float[rate * seconds];
        float a = 0, b = 0;
        for (var pass = 0; pass < 2; pass++) // 2周目を使い、頭と終わりをつなげる
            for (var i = 0; i < data.Length; i++)
            {
                random = i == 0 ? new(7) : random;
                a += ((float)random.NextDouble() * 2 - 1 - a) * 0.10f;
                b += (a - b) * 0.10f;
                data[i] = b * (2.6f + 0.7f * Mathf.Sin(i * Mathf.PI * 2 / data.Length) + 0.5f * Mathf.Sin(i * Mathf.PI * 6 / data.Length));
            }
        var clip = AudioClip.Create("breeze", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    public void Ui(UiSound sound)
    {
        if (ui == null) return;
        ui.PlayOneShot(sound switch { UiSound.Move => tick, UiSound.Submit => submit, UiSound.Cancel => cancel, UiSound.Win => win, _ => lose }, 0.8f);
    }

    /// <summary>ひづめの音。足が着いた瞬間に呼ぶ。</summary>
    public void Step(Vector3 position, float strength, bool mine) => Play(steps[step = (step + 1) % steps.Length], position, (mine ? 0.22f : 0.13f) * strength, Priority.Step, 0.82f, 0.10f);

    float windTo, skidTo, skidPitch = 1, windAt = -9;

    /// <summary>風と、横滑りの音。毎フレーム呼ぶ。呼ばれなくなったら消える。</summary>
    public void Wind(float speed, int drift)
    {
        (windTo, skidTo, windAt) = (speed * speed * 0.55f, drift >= 0 ? 0.34f : 0, Time.unscaledTime);
        if (drift >= 0) skidPitch = 0.72f + drift * 0.16f;
    }

    void LateUpdate()
    {
        if (wind == null) return;
        if (Time.unscaledTime - windAt > 0.2f) (windTo, skidTo) = (0, 0);
        var dt = Time.unscaledDeltaTime;
        wind.volume = Mathf.MoveTowards(wind.volume, windTo, dt * 1.2f);
        wind.pitch = 0.7f + wind.volume;
        skid.volume = Mathf.MoveTowards(skid.volume, skidTo, dt * 4);
        skid.pitch = Mathf.Lerp(skid.pitch, skidPitch, dt * 8);
    }

    void Play(AudioClip clip, Vector3 position, float volume, Priority priority, float pitch = 1, float vary = 0.06f)
    {
        if (clip == null || volume <= 0.01f) return;
        var now = Time.unscaledTime;
        Voice pick = null;
        foreach (var v in pool)
        {
            if (v is null) return;
            if (v.Until <= now) { pick = v; break; }
            if (v.Priority <= priority && (pick is null || v.Priority < pick.Priority || v.Priority == pick.Priority && v.Until < pick.Until)) pick = v;
        }
        if (pick is null) return;
        var s = pick.Source;
        s.Stop();
        s.transform.position = position;
        (s.clip, s.volume, s.pitch) = (clip, volume, pitch * (1 + UnityEngine.Random.Range(-vary, vary)));
        s.priority = 200 - (int)priority * 30;
        s.Play();
        (pick.Priority, pick.Until) = (priority, now + clip.length / s.pitch);
    }

    void On(in RaceEvent e)
    {
        var mine = e.Racer == Listener || e.Other == Listener;
        var at = e.Position.ToUnity();
        var loud = mine ? 1 : 0.6f;
        void P(AudioClip clip, float volume, Priority priority, float pitch = 1, float vary = 0.06f) => Play(clip, at, volume * loud, priority, pitch, vary);
        switch (e.Kind)
        {
            case RaceEventKind.Count: ui.PlayOneShot(count, 0.8f); break;
            case RaceEventKind.Go: ui.PlayOneShot(go, 0.9f); break;
            case RaceEventKind.StartDash when mine: P(spark, 0.8f, Priority.Hit); break;
            case RaceEventKind.StartFail when mine: ui.PlayOneShot(lose, 0.6f); break;
            case RaceEventKind.Hop: P(hop, 0.4f, Priority.Small); break;
            case RaceEventKind.Jump: P(hop, 0.7f, Priority.Item, 0.8f); Bleat(at, loud * 0.7f); break;
            case RaceEventKind.Land when e.Value > 20: P(land, Mathf.Clamp(e.Value * 0.007f, 0.2f, 0.9f), Priority.Item); break;
            case RaceEventKind.DriftLevel when mine: P(spark, 0.35f + e.Value * 0.12f, Priority.Item, 0.8f + e.Value * 0.22f, 0); break;
            case RaceEventKind.Boost: P(dash, 0.55f, Priority.Item, (BoostKind)e.Value is BoostKind.Drift1 ? 1.25f : 1); break;
            case RaceEventKind.Wall when e.Value > 1: P(wall, Mathf.Clamp(e.Value * 0.09f, 0.2f, 0.9f), Priority.Item, 0.85f); break;
            case RaceEventKind.Bump: P(bump, Mathf.Clamp(e.Value * 0.12f, 0.2f, 0.8f), Priority.Item); break;
            case RaceEventKind.Ram: P(ram, 0.7f, Priority.Item, 0.85f); break;
            case RaceEventKind.RamHit: P(ramHit, 1, Priority.Big); Bleat(at, loud); break;
            case RaceEventKind.Box: P(box, 0.7f, Priority.Item, 1.2f); if (e.Racer == Listener) ui.PlayOneShot(roulette, 0.6f); break;
            case RaceEventKind.ItemGet when e.Racer == Listener: ui.PlayOneShot(get, 0.6f); break;
            case RaceEventKind.ItemUse:
                switch ((ItemId)e.Value)
                {
                    case ItemId.Clippers: P(clippers, 0.8f, Priority.Item); break;
                    case ItemId.HayRoll: P(roll, 0.8f, Priority.Item, 0.8f); break;
                    case ItemId.Bell: P(bell, 1, Priority.Big, 0.6f, 0); break;
                    case ItemId.Golden: P(golden, 0.8f, Priority.Big, 1.2f, 0); break;
                    case ItemId.Dog: P(bark, 1, Priority.Big); break;
                }
                break;
            case RaceEventKind.Shear: P(shear, 1, Priority.Big, 1.3f); P(clippers, 0.8f, Priority.Hit, 1.4f); Bleat(at, loud); break;
            case RaceEventKind.Spin: P(spin, 1, Priority.Big); Bleat(at, loud); break;
            case RaceEventKind.Startle: P(startle, 0.6f, Priority.Hit, 1.3f); Bleat(at, loud); break;
            case RaceEventKind.Regrow when mine: P(regrow, 0.6f, Priority.Item); break;
            case RaceEventKind.Block: P(block, 0.7f, Priority.Hit, 1.4f); break;
            case RaceEventKind.BaleBreak: P(bale, 0.8f, Priority.Hit, 1.2f); break;
            case RaceEventKind.MoverHit: P(e.Value == 0 ? bump : mover, 1, Priority.Big); break;
            case RaceEventKind.MudIn: P(mud, 0.6f, Priority.Item, 0.8f); break;
            case RaceEventKind.DogNear when mine: P(bark, 0.9f, Priority.Hit); break;
            case RaceEventKind.Overtake when e.Racer == Listener: P(overtake, 0.45f, Priority.Small, 1.2f); break;
            case RaceEventKind.Lap when e.Racer == Listener: ui.PlayOneShot(lap, 0.7f); break;
            case RaceEventKind.Finish when e.Racer == Listener: ui.PlayOneShot(end, 1); ui.PlayOneShot(e.Value <= 3 ? win : lose, 0.8f); break;
        }
    }

    void Bleat(Vector3 at, float volume) => Play(bleat, at, volume * 0.8f, Priority.Hit, 1, 0.12f);
}
