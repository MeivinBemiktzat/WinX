using System;
using System.Collections.Generic;

namespace WinX.Models;

public enum StepKind { App, Url, Folder, Command, Delay }

/// <summary>שלב בודד בהרצת סביבת עבודה.</summary>
public sealed class WorkspaceStep
{
    public StepKind Kind { get; set; } = StepKind.App;

    /// <summary>נתיב תוכנה / כתובת URL / נתיב תיקייה / טקסט פקודה.</summary>
    public string Target { get; set; } = "";

    public string Arguments { get; set; } = "";

    /// <summary>עבור URL: פרופיל דפדפן (Chrome --profile-directory), ריק = ברירת מחדל.</summary>
    public string BrowserProfile { get; set; } = "";

    /// <summary>עבור Command: "cmd" או "powershell".</summary>
    public string Shell { get; set; } = "cmd";

    /// <summary>השהיה אחרי השלב (מילישניות).</summary>
    public int DelayMs { get; set; } = 0;

    /// <summary>מיקום/גודל חלון לאחר ההפעלה. ‎-1 = לא לשנות.</summary>
    public int WinX { get; set; } = -1;
    public int WinY { get; set; } = -1;
    public int WinW { get; set; } = -1;
    public int WinH { get; set; } = -1;

    public string Describe() => Kind switch
    {
        StepKind.App => $"תוכנה: {ShortName(Target)} {Arguments}",
        StepKind.Url => $"כתובת: {Target}" + (string.IsNullOrEmpty(BrowserProfile) ? "" : $" (פרופיל {BrowserProfile})"),
        StepKind.Folder => $"תיקייה: {Target}",
        StepKind.Command => $"{Shell}: {Target}",
        StepKind.Delay => $"השהיה: {DelayMs} מ\"ש",
        _ => Target
    };

    private static string ShortName(string p)
    {
        try { return System.IO.Path.GetFileName(p); } catch { return p; }
    }
}

/// <summary>סביבת עבודה מלאה עם שלבים, קיצור, טפט והתנהגות מעבר.</summary>
public sealed class Workspace
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "סביבה חדשה";
    public string Description { get; set; } = "";
    public string IconGlyph { get; set; } = "";

    public List<WorkspaceStep> Steps { get; set; } = new();

    /// <summary>טפט ייחודי לסביבה (אופציונלי).</summary>
    public string WallpaperPath { get; set; } = "";

    /// <summary>קיצור מקלדת גלובלי (למשל "Ctrl+Alt+1").</summary>
    public string Hotkey { get; set; } = "";

    /// <summary>תהליכים לסגירה בעת הפעלת הסביבה (שמות ללא סיומת).</summary>
    public List<string> CloseProcesses { get; set; } = new();

    /// <summary>תנאי הפעלה אופציונלי: "" / "time" (בטווח שעות) .</summary>
    public string ConditionType { get; set; } = "";
    public string ConditionFrom { get; set; } = "";
    public string ConditionTo { get; set; } = "";

    public bool CreatedDesktopShortcut { get; set; }
}
