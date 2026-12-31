using System;
using System.IO;
using MemoryPack;
using Microsoft.Extensions.Logging;
using ZLogger;

namespace SheepDerby.Model.Settings;

public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
    Records LoadRecords();
    void SaveRecords(Records records);
}

/// <summary>フォルダに settings.bin と records.bin を置く。壊れていれば初期値に戻る。</summary>
public sealed class SettingsStore(string directory, ILogger<SettingsStore> logger) : ISettingsStore
{
    readonly string settingsPath = Path.Combine(directory, "settings.bin"), recordsPath = Path.Combine(directory, "records.bin");

    public AppSettings Load() => Read<AppSettings>(settingsPath) ?? new();
    public void Save(AppSettings settings) => Write(settingsPath, MemoryPackSerializer.Serialize(settings));
    public Records LoadRecords() => Read<Records>(recordsPath) ?? new();
    public void SaveRecords(Records records) => Write(recordsPath, MemoryPackSerializer.Serialize(records));

    T Read<T>(string path) where T : class
    {
        try
        {
            if (File.Exists(path)) return MemoryPackSerializer.Deserialize<T>(File.ReadAllBytes(path));
        }
        catch (Exception e)
        {
            logger.ZLogWarning($"設定を読めないので使わずに続けます: {e.Message}");
        }
        return null;
    }

    void Write(string path, byte[] data)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var temp = path + ".tmp"; // 書き込み途中で落ちても元の設定が残るようにする
            File.WriteAllBytes(temp, data);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (Exception e)
        {
            logger.ZLogWarning($"設定を保存できません: {e.Message}");
        }
    }
}
