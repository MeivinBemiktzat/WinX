using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace WinX.Services;

public sealed class DockConfig
{
    public bool Enabled { get; set; }
    public string Position { get; set; } = "bottom"; // bottom/top/left/right
    public int IconSize { get; set; } = 48;
    public List<string> Items { get; set; } = new(); // נתיבי תוכנות
    public bool AutoHide { get; set; } = false;

    public int Opacity { get; set; } = 88;         // שקיפות רקע (0-100)
    public bool Magnify { get; set; } = true;      // הגדלה בריחוף (סגנון macOS)
    public bool ShowRunningDots { get; set; } = true; // מחוון אפליקציה פעילה
    public bool ShowLauncher { get; set; } = true; // כפתור פתיחת WinX בקצה
    public string Accent { get; set; } = "#4C8DFF";
}

/// <summary>ניהול תצורת ה-Dock ופתיחת/סגירת חלון ה-Dock.</summary>
public sealed class DockService
{
    private static readonly Lazy<DockService> _inst = new(() => new DockService());
    public static DockService Instance => _inst.Value;

    public DockConfig Config { get; private set; } = new();
    private object? _window; // Views.DockWindow (נשמר כ-object למניעת תלות מעגלית)
    private string File_ => Path.Combine(SettingsService.Instance.DataDirectory, "dock.json");

    private DockService() => Load();

    public void Load()
    {
        try { if (File.Exists(File_)) Config = JsonSerializer.Deserialize<DockConfig>(File.ReadAllText(File_)) ?? new(); }
        catch { Config = new(); }
    }

    public void Save()
    {
        try { File.WriteAllText(File_, JsonSerializer.Serialize(Config, new JsonSerializerOptions { WriteIndented = true })); } catch { }
    }

    public void SetWindow(object? w) => _window = w;
    public object? GetWindow() => _window;
}
