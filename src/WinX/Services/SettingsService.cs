using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using WinX.Models;

namespace WinX.Services;

/// <summary>
/// שירות מרכזי לשמירה וטעינה של הגדרות ב-JSON, עם גיבוי אוטומטי ושחזור.
/// </summary>
public sealed class SettingsService
{
    private static readonly Lazy<SettingsService> _instance = new(() => new SettingsService());
    public static SettingsService Instance => _instance.Value;

    private readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string RootDirectory { get; }
    public string SettingsFile { get; }
    public string BackupsDirectory { get; }
    public string DataDirectory { get; }

    public AppSettings Settings { get; private set; } = new();

    public event EventHandler? SettingsChanged;

    private SettingsService()
    {
        RootDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinX");
        SettingsFile = Path.Combine(RootDirectory, "settings.json");
        BackupsDirectory = Path.Combine(RootDirectory, "Backups");
        DataDirectory = Path.Combine(RootDirectory, "Data");
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(DataDirectory);
    }

    public void Load()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                var txt = File.ReadAllText(SettingsFile);
                var loaded = JsonSerializer.Deserialize<AppSettings>(txt, _json);
                if (loaded != null)
                {
                    Settings = loaded;
                    return;
                }
            }
        }
        catch
        {
            // קובץ פגום — ננסה לשחזר מגיבוי אחרון
            TryRestoreLatestBackup();
        }
        Settings = new AppSettings();
        Save();
    }

    public void Save()
    {
        try
        {
            var txt = JsonSerializer.Serialize(Settings, _json);
            File.WriteAllText(SettingsFile, txt);
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
        catch { /* נתעלם משגיאת כתיבה זמנית */ }
    }

    public string CreateBackup(string label = "manual")
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var file = Path.Combine(BackupsDirectory, $"settings-{stamp}-{label}.json");
        File.WriteAllText(file, JsonSerializer.Serialize(Settings, _json));
        return file;
    }

    public IEnumerable<FileInfo> ListBackups()
        => new DirectoryInfo(BackupsDirectory)
            .GetFiles("settings-*.json")
            .OrderByDescending(f => f.CreationTimeUtc);

    public bool RestoreBackup(string path)
    {
        try
        {
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), _json);
            if (loaded == null) return false;
            CreateBackup("pre-restore");
            Settings = loaded;
            Save();
            return true;
        }
        catch { return false; }
    }

    private void TryRestoreLatestBackup()
    {
        var latest = ListBackups().FirstOrDefault();
        if (latest != null) RestoreBackup(latest.FullName);
    }

    // ---- עזרי העדפות פר-כלי ----

    public string GetToolSetting(string toolId, string key, string fallback = "")
    {
        if (Settings.ToolSettings.TryGetValue(toolId, out var dict) &&
            dict.TryGetValue(key, out var val))
            return val;
        return fallback;
    }

    public void SetToolSetting(string toolId, string key, string value)
    {
        if (!Settings.ToolSettings.TryGetValue(toolId, out var dict))
        {
            dict = new Dictionary<string, string>();
            Settings.ToolSettings[toolId] = dict;
        }
        dict[key] = value;
        Save();
    }

    public bool IsFavorite(string toolId) => Settings.Favorites.Contains(toolId);

    public void ToggleFavorite(string toolId)
    {
        if (!Settings.Favorites.Remove(toolId))
            Settings.Favorites.Add(toolId);
        Save();
    }

    public void PushRecent(string toolId)
    {
        Settings.RecentTools.Remove(toolId);
        Settings.RecentTools.Insert(0, toolId);
        if (Settings.RecentTools.Count > 12)
            Settings.RecentTools = Settings.RecentTools.Take(12).ToList();
        Save();
    }

    public void ResetToDefaults()
    {
        CreateBackup("pre-reset");
        Settings = new AppSettings();
        Save();
    }

    public bool IsModuleEnabled(string toolId)
        => !Settings.ModuleEnabled.TryGetValue(toolId, out var en) || en;

    public void SetModuleEnabled(string toolId, bool enabled)
    {
        Settings.ModuleEnabled[toolId] = enabled;
        Save();
    }
}
