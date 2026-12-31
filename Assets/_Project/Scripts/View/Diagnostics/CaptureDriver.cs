using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using MessagePipe;
using R3;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Cpu;
using SheepDerby.Model.Race;
using SheepDerby.ViewModel;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VContainer;
using PlayerInput = SheepDerby.Model.Race.PlayerInput;

namespace SheepDerby.View;

/// <summary>
/// 起動引数 -capture フォルダ を付けたときだけ動く自己診断。
/// 仮想のキーボードとゲームパッドで一通り遊び、スクリーンショットと result.txt を残して終了する。
/// </summary>
public sealed partial class CaptureDriver : MonoBehaviour
{
    /// <summary>診断しないときは null。</summary>
    public static string OutputDirectory { get; } = Argument("-capture") is { } folder ? Directory.CreateDirectory(folder).FullName : null;

    static string Argument(string name)
    {
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    AppFlowViewModel flow;
    RaceViewModel race;
    ResultViewModel result;
    SettingsViewModel settings;
    BalanceFiles balance;
    LocalInput input;
    RaceDriver driver;
    Sfx sfx;
    Voices voices;

    StreamWriter report;
    int errors, failed, skipFrames;
    readonly int[] mine = new int[Enum.GetValues(typeof(RaceEventKind)).Length], everyone = new int[Enum.GetValues(typeof(RaceEventKind)).Length];
    readonly List<float> frames = [];

    Gamepad pad;
    Keyboard keyboard;

    [Inject]
    public void Construct(AppFlowViewModel flow, RaceViewModel race, ResultViewModel result, SettingsViewModel settings, BalanceFiles balance, LocalInput input, RaceDriver driver, Sfx sfx, Voices voices, ISubscriber<RaceEvent> events)
    {
        if (OutputDirectory is null) return;
        (this.flow, this.race, this.result, this.settings, this.balance, this.input, this.driver, this.sfx, this.voices) = (flow, race, result, settings, balance, input, driver, sfx, voices);
        report = new StreamWriter(Path.Combine(OutputDirectory, "result.txt")) { AutoFlush = true };
        Application.logMessageReceivedThreaded += OnLog;
        Application.runInBackground = true;
        events.Subscribe(e =>
        {
            everyone[(int)e.Kind]++;
            if (flow.Session.Value is { } s && e.Racer == s.LocalPlayer) mine[(int)e.Kind]++;
        }).AddTo(destroyCancellationToken);
        RunAsync(destroyCancellationToken).Forget();
    }

    void OnDestroy()
    {
        if (report is null) return;
        Application.logMessageReceivedThreaded -= OnLog;
        lock (report) report.Dispose();
    }

    void OnLog(string message, string stack, LogType type)
    {
        if (type is not (LogType.Exception or LogType.Error or LogType.Assert)) return;
        lock (report) { errors++; report.WriteLine($"LOG {type}: {message}\n{stack}"); }
    }

    void Update()
    {
        if (report is null) return;
        if (skipFrames > 0) skipFrames--; // 画像を書き出したフレームは遅くて当然なので数えない
        else if (flow.IsRunning && driver.Speed == 1) frames.Add(Time.unscaledDeltaTime);
    }

    void Check(string title, bool ok, string detail = "")
    {
        if (!ok) failed++;
        lock (report) report.WriteLine($"{(ok ? "OK  " : "FAIL")} {title} {detail}");
    }

    async UniTask ShotAsync(string shot, CancellationToken ct)
    {
        skipFrames = 12;
        ScreenCapture.CaptureScreenshot(Path.Combine(OutputDirectory, shot + ".png"));
        await UniTask.DelayFrame(2, cancellationToken: ct);
    }

    async UniTask<bool> UntilAsync(Func<bool> done, float seconds, CancellationToken ct, Action operate = null)
    {
        for (var end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
        {
            if (done()) { Release(); return true; }
            operate?.Invoke();
            await UniTask.Yield(ct);
        }
        Release();
        return done();
    }

    UniTask<bool> WaitAsync(float seconds, CancellationToken ct, Action operate = null) => UntilAsync(static () => false, seconds, ct, operate);

    void Release()
    {
        InputSystem.QueueStateEvent(pad, default(GamepadState));
        InputSystem.QueueStateEvent(keyboard, default(KeyboardState));
    }

    void Keys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

    async UniTask TapAsync(Key key, CancellationToken ct)
    {
        Keys(key);
        await UniTask.DelayFrame(3, cancellationToken: ct);
        Release();
        await UniTask.DelayFrame(3, cancellationToken: ct);
    }

    async UniTask RunAsync(CancellationToken ct)
    {
        try
        {
            pad = InputSystem.AddDevice<Gamepad>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            if (Mouse.current is { } mouse) InputSystem.DisableDevice(mouse); // 窓の上に置かれたマウスが、別の行を選ばないようにする
            await WaitAsync(1.2f, ct);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-video") >= 0) { await VideoAsync(ct); Application.Quit(); return; }
            await MenusAsync(ct);
            await DriveAsync(ct);
            await ItemsAsync(ct);
            await CupAsync(ct);
            await TimeAttackAsync(ct);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e) { Check("例外なし", false, e.ToString()); }
        frames.Sort();
        if (frames.Count > 60)
        {
            var sum = 0f;
            foreach (var x in frames) sum += x;
            lock (report) report.WriteLine($"INFO 描画 平均{frames.Count / sum:F0}fps　遅い1%は{1 / frames[(int)(frames.Count * 0.99f)]:F0}fps　{Screen.width}x{Screen.height}　計算 {driver.AverageStepMilliseconds:F3}ms");
        }
        Check("声が出た", voices.Count == 0 || voices.Said > 5, $"{voices.Count}個 {voices.Said}回");
        lock (report) report.WriteLine($"INFO 足りない効果音 {string.Join(", ", sfx.Missing)}");
        Check("エラーなし", errors == 0, $"{errors}件");
        lock (report) report.WriteLine(failed == 0 ? "PASSED" : $"FAILED {failed}");
        Application.Quit(failed == 0 ? 0 : 1);
    }

    /// <summary>キーだけで、タイトルからレースの始まりまで進む。</summary>
    async UniTask MenusAsync(CancellationToken ct)
    {
        await ShotAsync("01-title", ct);
        Check("最初の行が選ばれている", EventSystem.current.currentSelectedGameObject != null);
        flow.OpenCommand.Execute(AppPanel.HowTo);
        await WaitAsync(0.5f, ct);
        await ShotAsync("02-howto", ct);
        await TapAsync(Key.Escape, ct);
        Check("Esc で閉じる", flow.Panel.Value is AppPanel.None);
        flow.OpenCommand.Execute(AppPanel.Settings);
        await WaitAsync(0.5f, ct);
        await ShotAsync("03-settings", ct);
        var level = settings.CpuLevel.Value;
        await TapAsync(Key.RightArrow, ct);
        Check("左右で設定が変わる", settings.CpuLevel.Value == level + 1, $"{level}→{settings.CpuLevel.Value}");
        settings.CpuLevel.Set(level);
        await TapAsync(Key.Escape, ct);
        await TapAsync(Key.DownArrow, ct);
        await TapAsync(Key.Enter, ct);
        Check("1レースから乗り手選びへ", flow.Screen.Value is AppScreen.Rider && flow.Mode.Value is GameMode.Single);
        await TapAsync(Key.DownArrow, ct);
        await TapAsync(Key.DownArrow, ct);
        await WaitAsync(0.6f, ct);
        await ShotAsync("04-rider", ct);
        await TapAsync(Key.Enter, ct);
        Check("コース選びへ", flow.Screen.Value is AppScreen.Course && settings.Rider.Value == 2);
        await WaitAsync(0.6f, ct);
        await ShotAsync("05-course", ct);
        await TapAsync(Key.Enter, ct);
        Check("レースが始まる", flow.Screen.Value is AppScreen.Race);
    }

    ref Racer Me => ref flow.Session.Value.State.Racers[flow.Session.Value.LocalPlayer];

    /// <summary>キーボードとゲームパッドが、実際に羊へ届くかを確かめる。</summary>
    async UniTask DriveAsync(CancellationToken ct)
    {
        await WaitAsync(0.8f, ct);
        await ShotAsync("10-intro", ct);
        var state = flow.Session.Value.State;
        // 「1」が消える直前に踏む
        await UntilAsync(() => balance.Balance.Rules.CountdownFrames - state.PhaseTick < 34, 5, ct);
        await ShotAsync("11-count", ct);
        await UntilAsync(() => state.Phase is RacePhase.Racing, 3, ct, () => Keys(Key.W));
        Check("ロケットスタート", mine[(int)RaceEventKind.StartDash] == 1);
        await WaitAsync(0.35f, ct, () => Keys(Key.W));
        await ShotAsync("12-start", ct);
        await WaitAsync(1.2f, ct, () => Keys(Key.W));
        Check("W で走る", Me.Speed > 15, $"{Me.Speed:F1}m/s");
        await ShotAsync("13-run", ct);
        var hops = mine[(int)RaceEventKind.Hop];
        Check("Space で滑る", await UntilAsync(() => Me.Drifting, 1.5f, ct, () => Keys(Key.W, Key.D, Key.Space)) && mine[(int)RaceEventKind.Hop] > hops);
        await WaitAsync(0.3f, ct, () => Keys(Key.W, Key.D, Key.Space));
        await ShotAsync("14-drift", ct);
        var rams = mine[(int)RaceEventKind.Ram];
        await UntilAsync(() => mine[(int)RaceEventKind.Ram] > rams, 2, ct, () => { if (Time.frameCount % 12 < 6) Keys(Key.W, Key.J); else Keys(Key.W); });
        Check("J で頭突き", mine[(int)RaceEventKind.Ram] > rams);
        await WaitAsync(0.08f, ct);
        await ShotAsync("15-ram", ct);
        Me.Speed = 5;
        Me.Yaw = flow.Session.Value.Simulation.Course.Yaw(Me.S);
        await WaitAsync(1.2f, ct, () => InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1 }));
        Check("ゲームパッドで走る", Me.Speed > 10, $"{Me.Speed:F1}m/s");
        await UntilAsync(() => false, 0.35f, ct, () => Keys(Key.W, Key.L));
        await WaitAsync(0.2f, ct, () => Keys(Key.L));
        await TapAsync(Key.Escape, ct);
        Check("Esc で一時停止", flow.Screen.Value is AppScreen.Pause);
        await WaitAsync(0.4f, ct);
        await ShotAsync("16-pause", ct);
        var tick = state.Tick;
        await WaitAsync(0.2f, ct);
        Check("止まっている", state.Tick == tick);
        await TapAsync(Key.Escape, ct);
        Check("もう一度で再開", flow.Screen.Value is AppScreen.Race);
        Pilot();
        await WaitAsync(5, ct);
        await ShotAsync("17-pack", ct);
    }

    /// <summary>ここからは強い CPU に運転させる。</summary>
    void Pilot() => input.Autopilot = new CpuInputSource(flow.Session.Value.LocalPlayer, 0, balance.Balance.Cpu(5), 77);

    /// <summary>アイテムを1つずつ使い、見た目を撮る。</summary>
    async UniTask ItemsAsync(CancellationToken ct)
    {
        foreach (var id in (ItemId[])[ItemId.Hay, ItemId.Clippers, ItemId.HayRoll, ItemId.Bell, ItemId.Golden, ItemId.Dog])
        {
            ref var me = ref Me;
            (me.Item, me.Uses, me.Roulette, me.Spin, me.Stumble, me.Startle, me.Shorn) = (id, 1, 0, 0, 0, 0, 0);
            await UniTask.DelayFrame(3, cancellationToken: ct);
            var before = mine[(int)RaceEventKind.ItemUse];
            input.Autopilot = null;
            await UntilAsync(() => mine[(int)RaceEventKind.ItemUse] > before, 1.5f, ct, () => { if (Time.frameCount % 10 < 5) Keys(Key.W, Key.K); else Keys(Key.W); });
            Check($"アイテム {id}", mine[(int)RaceEventKind.ItemUse] > before);
            Pilot();
            await WaitAsync(0.22f, ct);
            await ShotAsync("2" + (int)id + "-" + id, ct);
            await WaitAsync(id is ItemId.Golden ? 1.4f : 0.6f, ct);
        }
        // やられた側の見た目
        ref var r = ref Me;
        (r.Golden, r.Shorn) = (0, 400);
        await WaitAsync(0.7f, ct);
        await ShotAsync("27-shorn", ct);
        r = ref Me;
        (r.Shorn, r.Spin, r.Invuln) = (0, balance.Balance.Rules.SpinFrames, 120);
        await WaitAsync(0.35f, ct);
        await ShotAsync("28-spin", ct);
        await WaitAsync(1, ct);
        // 着地の砂埃が、前を隠さないか
        r = ref Me;
        (r.Air, r.VerticalSpeed) = (true, 9);
        var lands = mine[(int)RaceEventKind.Land];
        Check("着地する", await UntilAsync(() => mine[(int)RaceEventKind.Land] > lands, 3, ct));
        await WaitAsync(0.3f, ct);
        await ShotAsync("29-land", ct);
        var frame = 0;
        driver.Speed = 6;
        await UntilAsync(() => Me.Finished, 40, ct, () => { if (frame++ == 200) ScreenCapture.CaptureScreenshot(Path.Combine(OutputDirectory, "29-far.png")); });
        driver.Speed = 1;
        Check("完走する", Me.Finished && Me.Lap > 3, $"{Me.Rank}位 {Format.Time(Me.FinishTick)}");
        await WaitAsync(2, ct);
        await ShotAsync("30-goal", ct);
        driver.Speed = 6;
        Check("結果が出る", await UntilAsync(() => flow.Screen.Value is AppScreen.Result, 10, ct));
        driver.Speed = 1;
        await WaitAsync(0.8f, ct);
        await ShotAsync("31-result", ct);
        flow.BackToTitleCommand.Execute(Unit.Default);
        await WaitAsync(0.3f, ct);
    }

    /// <summary>グランプリを早送りで通す。3コースの景色も撮る。</summary>
    async UniTask CupAsync(CancellationToken ct)
    {
        settings.Laps.Set(1);
        flow.PlayCommand.Execute(GameMode.GrandPrix);
        flow.PickRiderCommand.Execute(0);
        for (var round = 0; round < 3; round++)
        {
            Pilot();
            Check($"第{round + 1}戦", flow.Screen.Value is AppScreen.Race && (int)flow.Session.Value.Config.Course == round);
            driver.Speed = 4;
            foreach (var part in (float[])[0.12f, 0.36f, 0.62f, 0.86f])
            {
                await UntilAsync(() => Me.Lap >= 1 && Me.S / flow.Session.Value.Simulation.Course.Length > part || Me.Finished, 25, ct);
                driver.Speed = 1;
                await WaitAsync(0.7f, ct);
                await ShotAsync($"4{round}-{(int)(part * 100)}", ct);
                driver.Speed = 4;
            }
            driver.Speed = 8;
            Check($"第{round + 1}戦の結果", await UntilAsync(() => flow.Screen.Value is AppScreen.Result, 30, ct), result.Rows.Count > 0 ? $"{result.Place}位" : "");
            driver.Speed = 1;
            if (round == 2) { await WaitAsync(0.6f, ct); await ShotAsync("50-cup-result", ct); }
            flow.NextCommand.Execute(Unit.Default);
            await WaitAsync(0.3f, ct);
        }
        Check("総合結果", flow.Screen.Value is AppScreen.Cup && result.Rows.Count == Roster.All.Length);
        await WaitAsync(0.7f, ct);
        await ShotAsync("51-cup", ct);
        flow.NextCommand.Execute(Unit.Default);
        Check("起きたこと", everyone[(int)RaceEventKind.Box] > 0 && everyone[(int)RaceEventKind.ItemUse] > 6 && everyone[(int)RaceEventKind.Overtake] > 0 && everyone[(int)RaceEventKind.Jump] > 0,
            $"箱{everyone[(int)RaceEventKind.Box]} 頭突き命中{everyone[(int)RaceEventKind.RamHit]} 毛刈り{everyone[(int)RaceEventKind.Shear]} 転倒{everyone[(int)RaceEventKind.Spin]} ジャンプ{everyone[(int)RaceEventKind.Jump]} 追い抜き{everyone[(int)RaceEventKind.Overtake]}");
    }

    /// <summary>記録を残し、2回目に過去の自分と走る。</summary>
    async UniTask TimeAttackAsync(CancellationToken ct)
    {
        flow.PlayCommand.Execute(GameMode.TimeAttack);
        flow.PickRiderCommand.Execute(1);
        flow.PickCourseCommand.Execute((int)CourseId.SiloFarm);
        Pilot();
        driver.Speed = 8;
        Check("タイムアタックの記録", await UntilAsync(() => flow.Screen.Value is AppScreen.Result, 40, ct) && result.NewRecord, result.Rows.Count > 0 ? result.Rows[0].Time : "");
        flow.RetryCommand.Execute(Unit.Default);
        Pilot();
        Check("過去の自分が出る", flow.Ghost is not null);
        driver.Speed = 3;
        await UntilAsync(() => flow.Session.Value.State.RaceTick > 240, 10, ct);
        driver.Speed = 1;
        input.Autopilot = null;
        input.Injected = new(0, Buttons.None);
        await WaitAsync(0.6f, ct);
        await ShotAsync("60-ghost", ct);
        flow.BackToTitleCommand.Execute(Unit.Default);
        input.Injected = null;
        await WaitAsync(0.2f, ct);
    }
}
