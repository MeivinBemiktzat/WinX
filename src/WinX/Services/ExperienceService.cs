using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace WinX.Services;

/// <summary>
/// עיצוב/סביבה שלמה: אוסף כוונונים מתואמים (ערכת נושא, שורת משימות, Dock, טפט)
/// שמוחלים יחד, עם גיבוי (snapshot) ואפשרות חזרה.
/// </summary>
public sealed class ExperienceService
{
    private static readonly Lazy<ExperienceService> _inst = new(() => new ExperienceService());
    public static ExperienceService Instance => _inst.Value;

    private static readonly JsonSerializerOptions _fieldJson = new() { IncludeFields = true, WriteIndented = true };
    private const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string SearchKey = @"Software\Microsoft\Windows\CurrentVersion\Search";
    private string SnapshotFile => Path.Combine(SettingsService.Instance.DataDirectory, "experience-backup.json");

    public sealed class Experience
    {
        public string Id = "", Name = "", Desc = "", Theme = "System", Backdrop = "Mica";
        public int? TaskbarAlign;     // 0=left,1=center (Win11)
        public bool? HideWidgets, HideSearch, HideTaskView, ShowSeconds, SmallTaskbar;
        public bool DockEnabled;
        public string DockPosition = "bottom";
        public string[] Notes = Array.Empty<string>();
    }

    public IReadOnlyList<Experience> All => _all;
    private static readonly List<Experience> _all = new()
    {
        new(){ Id="mac", Name="Mac Experience", Desc="תחושת macOS: Dock תחתון במרכז, שורת משימות ממורכזת, מראה כהה ושקוף.",
               Theme="Dark", Backdrop="Acrylic", TaskbarAlign=1, HideWidgets=true, HideSearch=true, HideTaskView=true, DockEnabled=true, DockPosition="bottom",
               Notes=new[]{"מפעיל Dock תחתון בסגנון macOS","ממרכז את שורת המשימות ומסתיר ווידג'טים/חיפוש"} },
        new(){ Id="android", Name="Android Experience", Desc="בהשראת Android: Dock תחתון, מראה מודרני וממורכז.",
               Theme="System", Backdrop="Mica", TaskbarAlign=1, HideWidgets=false, HideTaskView=true, DockEnabled=true, DockPosition="bottom",
               Notes=new[]{"Dock כמשגר אפליקציות","שורת משימות ממורכזת"} },
        new(){ Id="chromeos", Name="ChromeOS Experience", Desc="בהשראת ChromeOS: מראה בהיר ונקי עם Dock (מדף).",
               Theme="Light", Backdrop="Mica", TaskbarAlign=1, HideWidgets=true, DockEnabled=true, DockPosition="bottom",
               Notes=new[]{"מדף (Shelf) תחתון","מראה בהיר ומינימלי"} },
        new(){ Id="minimal", Name="Minimal Experience", Desc="מינימליזם מוחלט: ללא ווידג'טים, ללא חיפוש, ללא תצוגת משימות.",
               Theme="System", Backdrop="Mica", HideWidgets=true, HideSearch=true, HideTaskView=true, ShowSeconds=false, DockEnabled=false,
               Notes=new[]{"מנקה את שורת המשימות מרכיבים מיותרים"} },
        new(){ Id="gaming", Name="Gaming Experience", Desc="סגנון גיימינג: כהה, מראה חד, שעון עם שניות.",
               Theme="Dark", Backdrop="MicaAlt", ShowSeconds=true, HideWidgets=true, DockEnabled=false,
               Notes=new[]{"מראה כהה ואגרסיבי","שעון מדויק עם שניות"} },
        new(){ Id="glass", Name="Glass Experience", Desc="עיצוב זכוכית שקוף: Acrylic בכל מקום, Dock שקוף.",
               Theme="Dark", Backdrop="Acrylic", DockEnabled=true, DockPosition="bottom",
               Notes=new[]{"אפקטי שקיפות וזכוכית","Dock שקוף"} },
        new(){ Id="retro", Name="Retro Experience", Desc="בהשראת Windows ישן: ללא שקיפות, שורת משימות קטנה בשמאל.",
               Theme="Light", Backdrop="None", TaskbarAlign=0, SmallTaskbar=true, HideWidgets=true, HideSearch=true, DockEnabled=false,
               Notes=new[]{"מבטל אפקטי רקע מודרניים","יישור לשמאל ואייקונים קטנים (Win10)"} },
        new(){ Id="tablet", Name="Tablet Experience", Desc="מותאם למגע: Dock גדול תחתון, מראה ממורכז.",
               Theme="System", Backdrop="Mica", TaskbarAlign=1, DockEnabled=true, DockPosition="bottom",
               Notes=new[]{"Dock גדול ונוח למגע"} },
        new(){ Id="productivity", Name="Productivity Experience", Desc="לעבודה ממוקדת: ללא הסחות, שעון מדויק, יישור לשמאל.",
               Theme="System", Backdrop="Mica", TaskbarAlign=0, HideWidgets=true, ShowSeconds=true, HideTaskView=false, DockEnabled=false,
               Notes=new[]{"מסיר הסחות דעת","שומר על תצוגת משימות לניהול ריבוי חלונות"} },
    };

    public Experience? ById(string id) => _all.Find(e => e.Id == id);

    private sealed class Snapshot
    {
        public string Theme = "System", Backdrop = "Mica";
        public Dictionary<string, int> Adv = new();
        public int SearchMode = 1;
        public bool DockEnabled;
        public string DockPosition = "bottom";
        public string Wallpaper = "";
        public bool HasData;
    }

    public bool HasSnapshot => File.Exists(SnapshotFile);

    public void TakeSnapshot()
    {
        var s = new Snapshot
        {
            Theme = SettingsService.Instance.Settings.Theme,
            Backdrop = SettingsService.Instance.Settings.BackdropMaterial,
            DockEnabled = DockService.Instance.Config.Enabled,
            DockPosition = DockService.Instance.Config.Position,
            Wallpaper = WallpaperService.GetCurrentWallpaper() ?? "",
            HasData = true
        };
        foreach (var n in new[] { "TaskbarAl", "TaskbarDa", "ShowTaskViewButton", "ShowSecondsInSystemClock", "TaskbarSmallIcons" })
            s.Adv[n] = ReadDword(Registry.CurrentUser, Adv, n, -1);
        s.SearchMode = ReadDword(Registry.CurrentUser, SearchKey, "SearchboxTaskbarMode", 1);
        File.WriteAllText(SnapshotFile, JsonSerializer.Serialize(s, _fieldJson));
        Log.Action("Experience", "snapshot taken");
    }

    public void Apply(Experience e, Action? openDock, Action? closeDock)
    {
        if (!HasSnapshot) TakeSnapshot();

        SettingsService.Instance.Settings.Theme = e.Theme;
        SettingsService.Instance.Settings.BackdropMaterial = e.Backdrop;
        SettingsService.Instance.Save();
        ThemeService.Instance.Apply();

        if (e.TaskbarAlign.HasValue) WriteDword(Adv, "TaskbarAl", e.TaskbarAlign.Value);
        if (e.HideWidgets.HasValue) WriteDword(Adv, "TaskbarDa", e.HideWidgets.Value ? 0 : 1);
        if (e.HideTaskView.HasValue) WriteDword(Adv, "ShowTaskViewButton", e.HideTaskView.Value ? 0 : 1);
        if (e.ShowSeconds.HasValue) WriteDword(Adv, "ShowSecondsInSystemClock", e.ShowSeconds.Value ? 1 : 0);
        if (e.SmallTaskbar.HasValue) WriteDword(Adv, "TaskbarSmallIcons", e.SmallTaskbar.Value ? 1 : 0);
        if (e.HideSearch.HasValue) WriteDword(SearchKey, "SearchboxTaskbarMode", e.HideSearch.Value ? 0 : 1);

        DockService.Instance.Config.Enabled = e.DockEnabled;
        DockService.Instance.Config.Position = e.DockPosition;
        DockService.Instance.Save();
        if (e.DockEnabled) openDock?.Invoke(); else closeDock?.Invoke();

        ApplyWallpaper(e.Id);

        RestartExplorer();
        Log.Action("Experience", $"applied '{e.Name}'");
    }

    public bool Revert(Action? openDock, Action? closeDock)
    {
        try
        {
            if (!File.Exists(SnapshotFile)) return false;
            var s = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(SnapshotFile), _fieldJson);
            if (s == null || !s.HasData) return false;

            SettingsService.Instance.Settings.Theme = s.Theme;
            SettingsService.Instance.Settings.BackdropMaterial = s.Backdrop;
            SettingsService.Instance.Save();
            ThemeService.Instance.Apply();

            foreach (var kv in s.Adv)
                if (kv.Value >= 0) WriteDword(Adv, kv.Key, kv.Value);
            if (s.SearchMode >= 0) WriteDword(SearchKey, "SearchboxTaskbarMode", s.SearchMode);

            DockService.Instance.Config.Enabled = s.DockEnabled;
            DockService.Instance.Config.Position = s.DockPosition;
            DockService.Instance.Save();
            if (s.DockEnabled) openDock?.Invoke(); else closeDock?.Invoke();

            if (!string.IsNullOrWhiteSpace(s.Wallpaper) && File.Exists(s.Wallpaper))
                WallpaperService.SetWallpaper(s.Wallpaper);

            RestartExplorer();
            Log.Action("Experience", "reverted to snapshot");
            return true;
        }
        catch (Exception ex) { Log.Error("Experience", ex); return false; }
    }

    private static int ReadDword(RegistryKey hive, string path, string name, int def)
    {
        try { using var k = hive.OpenSubKey(path); return k?.GetValue(name) is int v ? v : def; }
        catch { return def; }
    }

    private static void WriteDword(string path, string name, int val)
    {
        try { using var k = Registry.CurrentUser.CreateSubKey(path); k?.SetValue(name, val, RegistryValueKind.DWord); }
        catch (Exception ex) { Log.Error("Experience", ex); }
    }

    private void ApplyWallpaper(string id)
    {
        try
        {
            var src = Path.Combine(AppContext.BaseDirectory, "Assets", "Wallpapers", id + ".jpg");
            if (!File.Exists(src)) return;
            var dir = Path.Combine(SettingsService.Instance.DataDirectory, "Wallpapers");
            Directory.CreateDirectory(dir);
            var dst = Path.Combine(dir, id + ".jpg");
            File.Copy(src, dst, true);
            WallpaperService.SetWallpaper(dst);
        }
        catch (Exception ex) { Log.Error("Experience", ex); }
    }

    public static void RestartExplorer()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("explorer")) p.Kill();
            // Windows מפעיל מחדש את explorer אוטומטית; ליתר ביטחון:
            Process.Start("explorer.exe");
        }
        catch (Exception ex) { Log.Error("Experience", ex); }
    }
}
