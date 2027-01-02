using System;
using System.Collections.Generic;
using System.Diagnostics;
using MessagePipe;
using Microsoft.Extensions.Logging;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;
using SheepDerby.View.Characters;
using SheepDerby.View.Farm;
using SheepDerby.View.Sheep;
using SheepDerby.ViewModel;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using ZLogger;

namespace SheepDerby.View;

/// <summary>レースを1秒60回の固定刻みで進め、画面には前後のフレームの間を補間して見せる。</summary>
[DefaultExecutionOrder(100)] // 入力を読んだ後に計算する
public sealed class RaceDriver : MonoBehaviour
{
    const int MaxSteps = 5;

    [SerializeField] internal CharacterCatalog people;
    [SerializeField] internal SheepCatalog sheep;
    [SerializeField] internal Material ghostMaterial;
    /// <summary>CourseId の順。</summary>
    [SerializeField] internal CourseView[] courses;

    AppFlowViewModel flow;
    BalanceFiles balance;
    RaceCamera raceCamera;
    RaceEffects effects;
    FarmObjects objects;
    LocalInput input;
    Sfx sfx;
    Voices voices;
    CueViewModel cues;
    IPublisher<RaceEvent> events;
    ILogger<RaceDriver> logger;

    readonly List<RacerView> racers = [];
    RacerView ghost;
    RaceSession session;
    Racer[] before = [];
    Racer ghostBefore;
    float accumulator, finished;
    readonly Stopwatch stopwatch = new();
    int steps;

    /// <summary>計算を進める速さ。自動確認の早送りに使う。</summary>
    internal float Speed { get; set; } = 1;
    /// <summary>計算1フレームにかかった時間の平均 (ms)。</summary>
    internal double AverageStepMilliseconds => steps == 0 ? 0 : stopwatch.Elapsed.TotalMilliseconds / steps;
    public IReadOnlyList<RacerView> Racers => racers;

    [Inject]
    public void Construct(AppFlowViewModel flow, BalanceFiles balance, RaceCamera raceCamera, RaceEffects effects, FarmObjects objects, LocalInput input, Sfx sfx, Voices voices, CueViewModel cues, IPublisher<RaceEvent> events, ILogger<RaceDriver> logger)
    {
        (this.flow, this.balance, this.raceCamera, this.effects, this.objects, this.input, this.sfx, this.voices, this.cues, this.events, this.logger) =
            (flow, balance, raceCamera, effects, objects, input, sfx, voices, cues, events, logger);
        foreach (var x in courses) x.Show(false);
    }

    void Update()
    {
        if (flow is null) return;
        if (Keyboard.current is { f5Key.wasPressedThisFrame: true }) ReloadBalance();
        // メニューは写真で覆われるので、裏の牧場は描かない
        var visible = flow.Screen.Value is AppScreen.Race or AppScreen.Pause or AppScreen.Result;
        raceCamera.Camera.cullingMask = visible ? ~0 : 0;
        effects.Paused = flow.Screen.Value is AppScreen.Pause;
        if (flow.Session.Value is not { } next) return;
        if (next != session) Begin(next);
        if (!visible) return;
        var dt = Mathf.Min(FrameClock.Delta, 0.1f);
        if (flow.IsRunning) Advance(dt);
        Show(flow.Screen.Value is AppScreen.Pause ? 0 : dt);
    }

    void Begin(RaceSession next)
    {
        session = next;
        (accumulator, finished) = (0, 0);
        foreach (var x in racers) x.Destroy();
        racers.Clear();
        ghost?.Destroy();
        ghost = null;
        for (var i = 0; i < courses.Length; i++) courses[i].Show(false);
        courses[(int)next.Config.Course].Show(true);
        foreach (var x in next.State.Racers) racers.Add(new(sheep, people, x.Rider, transform));
        if (flow.Ghost is { } g) ghost = new(sheep, people, g.State.Racers[0].Rider, transform, ghostMaterial);
        before = (Racer[])next.State.Racers.Clone();
        if (flow.Ghost is not null) ghostBefore = flow.Ghost.State.Racers[0];
        effects.Clear();
        objects.Begin(next.Simulation, courses[(int)next.Config.Course].watchers, effects);
        (raceCamera.Listener, sfx.Listener) = (next.LocalPlayer, next.LocalPlayer);
        Show(0.016f);
        raceCamera.Snap(racers[next.LocalPlayer]);
        logger.ZLogInformation($"レース開始: {next.Simulation.Course.Name} {next.Config.Riders.Length}頭 {next.Config.Laps}周 種{next.Config.Seed}");
    }

    void Advance(float dt)
    {
        accumulator += dt * Speed;
        var limit = Mathf.Max(MaxSteps, Mathf.CeilToInt(MaxSteps * Speed));
        for (var n = 0; accumulator >= Simulation.Dt && flow.IsRunning; n++)
        {
            if (n >= limit) { accumulator = 0; break; } // 重い時は遅れを取り戻そうとせず、ゲームのほうを遅くする
            Array.Copy(session.State.Racers, before, before.Length);
            if (flow.Ghost is not null) ghostBefore = flow.Ghost.State.Racers[0];
            stopwatch.Start();
            var stepped = session.TryStep();
            stopwatch.Stop();
            if (!stepped) { accumulator = Simulation.Dt; break; }
            steps++;
            accumulator -= Simulation.Dt;
            var list = session.Events;
            for (var i = 0; i < list.Count; i++)
            {
                var e = list[i];
                events.Publish(e);
                cues.On(e);
                if (e.Racer >= 0) racers[e.Racer].On(e, true);
                if (e.Other >= 0) racers[e.Other].On(e, false);
            }
            flow.AfterTick();
        }
    }

    void Show(float dt)
    {
        var (state, sim) = (session.State, session.Simulation);
        var alpha = Mathf.Clamp01(accumulator / Simulation.Dt);
        var motion = Mathf.Min(0.1f, dt * Mathf.Max(1, Speed));
        for (var i = 0; i < racers.Count; i++)
        {
            ref readonly var r = ref state.Racers[i];
            racers[i].Tick(sim, before[i], r, alpha, motion, r.Rank, effects, voices.Mouth(i));
            if (Web.Phone) racers[i].Simplify(raceCamera.transform.position);
            if (racers[i].Stepped && dt > 0 && !r.Air) sfx.Step(racers[i].Position, Mathf.Clamp01(r.Speed / 44), i == session.LocalPlayer);
        }
        ghost?.Tick(flow.Ghost.Simulation, ghostBefore, flow.Ghost.State.Racers[0], alpha, motion, 1, effects, 0);
        ref readonly var me = ref state.Racers[session.LocalPlayer];
        var view = racers[session.LocalPlayer];
        objects.Tick(sim, alpha, motion, view.Position);
        if (dt <= 0) return;
        effects.Floor = view.GroundY;
        if (me.Finished) finished += dt;
        var rules = sim.Balance.Rules;
        var intro = state.Phase is RacePhase.Countdown ? Mathf.Clamp01(1 - state.PhaseTick / (rules.CountdownFrames - 150f)) : 0;
        raceCamera.Tick(view, me, sim.Course, rules.TopSpeed, input.LookBack && !me.Finished, intro, finished, motion);
        sfx.Wind(Mathf.Clamp01(me.Speed / 72), me.Drifting && !me.Air ? me.DriftLevel : -1);
        voices.Follow(this);
    }

    /// <summary>調整表を読み直し、いまのレースに効かせる。書き間違えていたら元のまま続ける。</summary>
    void ReloadBalance()
    {
        try
        {
            var next = balance.Reload();
            if (session is not null && !session.Config.TimeAttack) session.Simulation.Balance = next; // 記録のかかる走りには効かせない
            logger.ZLogInformation($"調整表を読み直しました");
        }
        catch (Exception e)
        {
            logger.ZLogWarning($"調整表を読み直せません: {e.Message}");
        }
    }
}
