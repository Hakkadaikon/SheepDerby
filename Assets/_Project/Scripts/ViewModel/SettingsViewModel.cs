using System;
using R3;
using SheepDerby.Model;
using SheepDerby.Model.Settings;

namespace SheepDerby.ViewModel;

/// <summary>範囲の決まった設定。範囲外の初期値は収める。</summary>
public sealed class SettingProperty<T>(T value, T min, T max) : ReactiveProperty<T>(Clamp(value, min, max)) where T : IComparable<T>
{
    public T Min { get; } = min;
    public T Max { get; } = max;
    public void Set(T value) => Value = Clamp(value, Min, Max);
    static T Clamp(T value, T min, T max) => value.CompareTo(min) < 0 ? min : value.CompareTo(max) > 0 ? max : value;
}

/// <summary>設定。各項目の ReactiveProperty・範囲・Load・Snapshot・変更通知は AppSettings の [Setting] から生成される。</summary>
[GenerateSettings(typeof(AppSettings))]
public sealed partial class SettingsViewModel : IDisposable
{
    readonly ISettingsStore store;
    readonly IDisposable autoSave;

    public SettingsViewModel(ISettingsStore store)
    {
        this.store = store;
        Load(store.Load());
        autoSave = Disposable.Combine(
            OccasionalChanges.Debounce(TimeSpan.FromSeconds(1)).Subscribe(this, static (_, self) => self.Save()),
            FrequentChanges.ThrottleLast(TimeSpan.FromSeconds(15)).Subscribe(this, static (_, self) => self.Save()));
    }

    public AppSettings Current => Snapshot();
    public void Save() => store.Save(Snapshot());
    /// <summary>初期値に戻す。選んだ乗り手とコースは設定ではないので残す。</summary>
    public void Reset() => Assign(new() { Rider = Rider.Value, Course = Course.Value });

    public void Dispose()
    {
        autoSave.Dispose();
        Save();
    }
}
