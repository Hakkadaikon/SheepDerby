using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Characters;
using SheepDerby.Model.Courses;
using SheepDerby.Model.Cpu;
using SheepDerby.Model.Race;
using SheepDerby.ViewModel;
using Unity.Collections;
using UnityEngine;

namespace SheepDerby.View;

/// <summary>
/// 起動引数 -video を -capture と一緒に付けたとき、紹介動画のもとになる絵と音を1コマずつ書き出す。
/// 描画が遅くても、出来上がりは毎秒60コマのなめらかな動きになる。Editor の VideoMaker が mp4 にまとめる。
/// </summary>
public sealed partial class CaptureDriver
{
    const int VideoRate = 60;
    int shots;

    async UniTask VideoAsync(CancellationToken ct)
    {
        settings.Laps.Set(3);
        settings.CpuLevel.Set(5);
        using var sound = new BinaryWriter(File.Create(Path.Combine(OutputDirectory, "sound.f32")));
        Time.captureFramerate = VideoRate;
        AudioRenderer.Start();
        lock (report) report.WriteLine($"INFO 音 {AudioSettings.outputSampleRate}Hz {AudioSettings.speakerMode}");

        // 1. スタートから飛び出す
        await StartAsync(0, 0);
        await FastAsync(s => s.PhaseTick > balance.Balance.Rules.CountdownFrames - 50 || s.Phase is not RacePhase.Countdown);
        await FilmAsync(3.1f);
        // 2. 穀物の間をドリフトで抜け、黄金の毛で突き抜ける
        await StartAsync(2, 1);
        await FastAsync(static s => s.RaceTick > 420);
        Give(ItemId.Golden);
        await FilmAsync(2.7f);
        // 3. 夕方の丘で競り合う
        await StartAsync(1, 2);
        await FastAsync(static s => s.RaceTick > 300);
        await FilmAsync(2.4f);
        // 4. 題
        flow.BackToTitleCommand.Execute(Unit.Default);
        await SkipAsync(50);
        await FilmAsync(1.8f);
        AudioRenderer.Stop();
        Time.captureFramerate = 0;

        async UniTask StartAsync(int rider, int course)
        {
            flow.BackToTitleCommand.Execute(Unit.Default);
            await SkipAsync(5);
            flow.PlayCommand.Execute(GameMode.Single);
            flow.PickRiderCommand.Execute(rider);
            flow.PickCourseCommand.Execute(course);
            await SkipAsync(5);
            input.Autopilot = new CpuInputSource(flow.Session.Value.LocalPlayer, 0, balance.Balance.Cpu(4), 77);
        }

        void Give(ItemId item)
        {
            ref var me = ref Me;
            (me.Item, me.Uses, me.Roulette) = (item, 1, 0);
        }

        async UniTask FastAsync(Func<RaceState, bool> until)
        {
            for (var i = 0; i < 3000 && !until(flow.Session.Value.State); i++) await SkipAsync(1);
            await SkipAsync(2);
        }

        // 撮らないコマの音は捨てる
        async UniTask SkipAsync(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await UniTask.WaitForEndOfFrame(ct);
                Listen(null);
            }
        }

        async UniTask FilmAsync(float seconds)
        {
            for (var i = 0; i < seconds * VideoRate; i++)
            {
                await UniTask.WaitForEndOfFrame(ct);
                Listen(sound);
                if (i % 30 == 0) lock (report) report.WriteLine($"INFO コマ {shots} レース {(flow.Session.Value is { } x ? x.State.Tick : -1)}");
                var picture = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(OutputDirectory, $"f{shots++:D4}.jpg"), picture.EncodeToJPG(96));
                Destroy(picture);
            }
        }

        static void Listen(BinaryWriter to)
        {
            var channels = AudioSettings.speakerMode is AudioSpeakerMode.Mono ? 1 : 2;
            using var samples = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame() * channels, Allocator.Temp);
            if (!AudioRenderer.Render(samples) || to is null) return;
            foreach (var x in samples) to.Write(x);
        }
    }
}
