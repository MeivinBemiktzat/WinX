using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using WinX.Helpers;
using WinX.Models;

namespace WinX.Services;

/// <summary>
/// ניהול והרצה של סביבות עבודה מתקדמות.
/// </summary>
public sealed class WorkspaceService
{
    private static readonly Lazy<WorkspaceService> _inst = new(() => new WorkspaceService());
    public static WorkspaceService Instance => _inst.Value;

    private readonly JsonSerializerOptions _json = new() { WriteIndented = true };
    public List<Workspace> Workspaces { get; private set; } = new();

    private string File_ => Path.Combine(SettingsService.Instance.DataDirectory, "workspaces.json");

    private WorkspaceService() => Load();

    public void Load()
    {
        try
        {
            if (File.Exists(File_))
                Workspaces = JsonSerializer.Deserialize<List<Workspace>>(File.ReadAllText(File_)) ?? new();
        }
        catch (Exception ex) { Log.Error("Workspaces", ex); Workspaces = new(); }
    }

    public void Save()
    {
        try { File.WriteAllText(File_, JsonSerializer.Serialize(Workspaces, _json)); }
        catch (Exception ex) { Log.Error("Workspaces", ex); }
    }

    public Workspace? ById(string id) => Workspaces.FirstOrDefault(w => w.Id == id);

    public Workspace Create(string name)
    {
        var w = new Workspace { Name = name };
        Workspaces.Add(w); Save();
        Log.Action("Workspaces", $"created '{name}'");
        return w;
    }

    public void Delete(Workspace w) { Workspaces.Remove(w); Save(); Log.Action("Workspaces", $"deleted '{w.Name}'"); }

    public Workspace Duplicate(Workspace w)
    {
        var json = JsonSerializer.Serialize(w);
        var copy = JsonSerializer.Deserialize<Workspace>(json)!;
        copy.Id = Guid.NewGuid().ToString("N")[..8];
        copy.Name = w.Name + " (עותק)";
        copy.CreatedDesktopShortcut = false;
        Workspaces.Add(copy); Save();
        return copy;
    }

    public string Export(Workspace w) => JsonSerializer.Serialize(w, _json);

    public Workspace? Import(string json)
    {
        try
        {
            var w = JsonSerializer.Deserialize<Workspace>(json);
            if (w == null) return null;
            w.Id = Guid.NewGuid().ToString("N")[..8];
            Workspaces.Add(w); Save();
            return w;
        }
        catch (Exception ex) { Log.Error("Workspaces", ex); return null; }
    }

    public bool ConditionMet(Workspace w)
    {
        if (w.ConditionType != "time") return true;
        if (TimeSpan.TryParse(w.ConditionFrom, out var f) && TimeSpan.TryParse(w.ConditionTo, out var t))
        {
            var now = DateTime.Now.TimeOfDay;
            return f <= t ? (now >= f && now <= t) : (now >= f || now <= t);
        }
        return true;
    }

    /// <summary>מריץ סביבת עבודה: מבצע את כל השלבים לפי הסדר.</summary>
    public async Task LaunchAsync(Workspace w, Action<string>? progress = null)
    {
        Log.Action("Workspaces", $"launching '{w.Name}'");

        // סגירת תהליכים שהוגדרו
        foreach (var pn in w.CloseProcesses)
        {
            foreach (var p in Process.GetProcessesByName(pn.Replace(".exe", "")))
                try { p.CloseMainWindow(); } catch { }
        }

        // טפט ייחודי
        if (!string.IsNullOrWhiteSpace(w.WallpaperPath) && File.Exists(w.WallpaperPath))
            WallpaperService.SetWallpaper(w.WallpaperPath);

        foreach (var step in w.Steps)
        {
            try
            {
                progress?.Invoke(step.Describe());
                await RunStepAsync(step);
            }
            catch (Exception ex) { Log.Error("Workspaces", $"step failed: {ex.Message}"); }
            if (step.DelayMs > 0) await Task.Delay(step.DelayMs);
        }
        Log.Action("Workspaces", $"launched '{w.Name}'");
    }

    private async Task RunStepAsync(WorkspaceStep step)
    {
        switch (step.Kind)
        {
            case StepKind.Delay:
                await Task.Delay(Math.Max(0, step.DelayMs));
                break;

            case StepKind.Folder:
                if (!string.IsNullOrWhiteSpace(step.Target))
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{step.Target}\"") { UseShellExecute = true });
                break;

            case StepKind.Url:
                LaunchUrl(step);
                break;

            case StepKind.Command:
                var exe = step.Shell == "powershell" ? "powershell.exe" : "cmd.exe";
                var pre = step.Shell == "powershell" ? "-NoExit -Command" : "/k";
                Process.Start(new ProcessStartInfo(exe, $"{pre} {step.Target}") { UseShellExecute = true });
                break;

            case StepKind.App:
                var proc = StartApp(step);
                if (proc != null && (step.WinX >= 0 || step.WinW > 0))
                    await PositionWindowAsync(proc, step);
                break;
        }
    }

    private Process? StartApp(WorkspaceStep step)
    {
        if (string.IsNullOrWhiteSpace(step.Target)) return null;
        var psi = new ProcessStartInfo(step.Target)
        {
            Arguments = step.Arguments,
            UseShellExecute = true
        };
        try { return Process.Start(psi); } catch (Exception ex) { Log.Error("Workspaces", ex); return null; }
    }

    private void LaunchUrl(WorkspaceStep step)
    {
        if (string.IsNullOrWhiteSpace(step.Target)) return;
        if (!string.IsNullOrWhiteSpace(step.BrowserProfile))
        {
            // ניסיון לפתוח ב-Chrome עם פרופיל מסוים
            var chrome = FindChrome();
            if (chrome != null)
            {
                Process.Start(new ProcessStartInfo(chrome,
                    $"--profile-directory=\"{step.BrowserProfile}\" \"{step.Target}\"") { UseShellExecute = true });
                return;
            }
        }
        Process.Start(new ProcessStartInfo(step.Target) { UseShellExecute = true });
    }

    private static string? FindChrome()
    {
        string[] paths =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "Application", "chrome.exe"),
        };
        return paths.FirstOrDefault(File.Exists);
    }

    private async Task PositionWindowAsync(Process proc, WorkspaceStep step)
    {
        for (int i = 0; i < 25; i++)
        {
            try
            {
                proc.Refresh();
                if (proc.MainWindowHandle != IntPtr.Zero)
                {
                    var h = proc.MainWindowHandle;
                    int x = step.WinX >= 0 ? step.WinX : 0;
                    int y = step.WinY >= 0 ? step.WinY : 0;
                    int cw = step.WinW > 0 ? step.WinW : 0;
                    int ch = step.WinH > 0 ? step.WinH : 0;
                    uint flags = Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW;
                    if (cw <= 0 || ch <= 0) flags |= Native.SWP_NOSIZE;
                    if (step.WinX < 0) flags |= Native.SWP_NOMOVE;
                    Native.SetWindowPos(h, IntPtr.Zero, x, y, cw, ch, flags);
                    return;
                }
            }
            catch { }
            await Task.Delay(200);
        }
    }

    // ===== קיצור דרך בשולחן העבודה =====
    public bool CreateDesktopShortcut(Workspace w, string? iconPath = null)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var safeName = string.Join("_", w.Name.Split(Path.GetInvalidFileNameChars()));
            var lnk = Path.Combine(desktop, safeName + ".lnk");
            var icon = iconPath ?? exe;

            // יצירת קיצור דרך דרך WScript.Shell (אמין, ללא תלות ב-COM interop)
            var ps = $"$s=(New-Object -ComObject WScript.Shell).CreateShortcut('{lnk}');" +
                     $"$s.TargetPath='{exe}';$s.Arguments='--run-workspace {w.Id}';" +
                     $"$s.IconLocation='{icon}';$s.Description='WinX - {w.Name}';$s.Save()";
            var psi = new ProcessStartInfo("powershell.exe",
                $"-NoProfile -WindowStyle Hidden -Command \"{ps}\"")
            { UseShellExecute = false, CreateNoWindow = true };
            Process.Start(psi)?.WaitForExit(8000);
            w.CreatedDesktopShortcut = true; Save();
            Log.Action("Workspaces", $"desktop shortcut created for '{w.Name}'");
            return File.Exists(lnk);
        }
        catch (Exception ex) { Log.Error("Workspaces", ex); return false; }
    }
}
