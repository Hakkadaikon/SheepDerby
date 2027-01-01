using System.IO;
using MessagePipe;
using Microsoft.Extensions.Logging;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;
using SheepDerby.Model.Settings;
using SheepDerby.ViewModel;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using ZLogger;
using ZLogger.Unity;

namespace SheepDerby.View;

/// <summary>Model → ViewModel → View を組み立てる唯一の場所。</summary>
public sealed class GameLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        QualitySettings.vSyncCount = 1;
        var dataDir = CaptureDriver.OutputDirectory ?? Application.persistentDataPath; // 自動確認では人の設定に触れない

        // ログ
        var factory = LoggerFactory.Create(x =>
        {
            x.SetMinimumLevel(LogLevel.Information);
            x.AddZLoggerUnityDebug();
            if (!Web.Is) x.AddZLoggerFile(Path.Combine(dataDir, "game.log"));
        });
        builder.Register<ILoggerFactory>(_ => factory, Lifetime.Singleton);
        builder.Register(typeof(Logger<>), Lifetime.Singleton).As(typeof(ILogger<>));

        // メッセージ。計算の中で起きたことを、音・エフェクト・カメラへ配る
        builder.RegisterMessageBroker<RaceEvent>(builder.RegisterMessagePipe());

        Web.Lighten();

        // Model
        if (Web.Is) builder.Register<WebSettingsStore>(Lifetime.Singleton).As<ISettingsStore>();
        else builder.Register<ISettingsStore>(r => new SettingsStore(dataDir, r.Resolve<ILogger<SettingsStore>>()), Lifetime.Singleton);
        builder.Register<BalanceFiles>(Lifetime.Singleton).As<IBalanceSource>().AsSelf();

        // ViewModel
        builder.Register<SettingsViewModel>(Lifetime.Singleton);
        builder.Register<RaceViewModel>(Lifetime.Singleton);
        builder.Register<ResultViewModel>(Lifetime.Singleton);
        builder.Register<RecordViewModel>(Lifetime.Singleton);
        builder.Register<AppFlowViewModel>(Lifetime.Singleton);
        builder.Register<CueViewModel>(Lifetime.Singleton);

        // View
        builder.RegisterComponentInHierarchy<LocalInput>().As<IInputSource>().AsSelf();
        builder.RegisterComponentInHierarchy<RaceCamera>();
        builder.RegisterComponentInHierarchy<RaceEffects>();
        builder.RegisterComponentInHierarchy<FarmObjects>();
        builder.RegisterComponentInHierarchy<Sfx>();
        builder.RegisterComponentInHierarchy<Voices>();
        builder.RegisterComponentInHierarchy<RaceDriver>();
        builder.RegisterComponentInHierarchy<UiRoot>();
        builder.RegisterComponentInHierarchy<CaptureDriver>();
        builder.RegisterDisposeCallback(_ => factory.Dispose());
    }
}
