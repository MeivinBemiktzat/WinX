using System.Collections.Generic;

namespace WinX.Models;

/// <summary>
/// הגדרות האפליקציה הנשמרות כקובץ JSON תחת %LOCALAPPDATA%\WinX.
/// הקובץ נשמר בין עדכוני גרסה כדי לשמר את העדפות המשתמש.
/// </summary>
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary>"System" / "Light" / "Dark"</summary>
    public string Theme { get; set; } = "System";

    /// <summary>"Mica" / "MicaAlt" / "Acrylic" / "None"</summary>
    public string BackdropMaterial { get; set; } = "Mica";

    /// <summary>"he-IL" / "en-US"</summary>
    public string Language { get; set; } = "he-IL";

    public bool AnimationsEnabled { get; set; } = true;
    public bool StartMinimized { get; set; } = false;
    public bool RunAtStartup { get; set; } = false;
    public bool ConfirmSystemChanges { get; set; } = true;
    public bool CreateRestorePoints { get; set; } = true;
    public bool CloseToTray { get; set; } = true;

    public double WindowWidth { get; set; } = 1200;
    public double WindowHeight { get; set; } = 780;

    public List<string> Favorites { get; set; } = new();
    public List<string> RecentTools { get; set; } = new();

    public string? AccentColorHex { get; set; }

    /// <summary>מצב מודולים: מזהה כלי -> מופעל/מושבת.</summary>
    public Dictionary<string, bool> ModuleEnabled { get; set; } = new();

    /// <summary>הגדרות פר-כלי בפורמט חופשי (JSON מקונן).</summary>
    public Dictionary<string, Dictionary<string, string>> ToolSettings { get; set; } = new();
}
