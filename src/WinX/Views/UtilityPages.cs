using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

// ==================== מידע רשת ====================
public sealed class NetworkPage : ToolPage
{
    protected override string ToolId => "network";
    protected override void BuildContent(StackPanel root)
    {
        var adapters = new StackPanel { Spacing = 8 };
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback))
        {
            var props = ni.GetIPProperties();
            var ipv4 = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address.ToString() ?? "—";
            var gw = props.GatewayAddresses.FirstOrDefault()?.Address.ToString() ?? "—";
            var speed = ni.Speed > 0 ? (ni.Speed / 1_000_000) + " Mbps" : "—";
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = ni.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = $"סוג: {ni.NetworkInterfaceType} · מהירות: {speed}", Opacity = 0.7, FontSize = 12 });
            sp.Children.Add(new TextBlock { Text = $"IPv4: {ipv4} · שער: {gw}", Opacity = 0.7, FontSize = 12, IsTextSelectionEnabled = true });
            sp.Children.Add(new TextBlock { Text = "MAC: " + string.Join(":", ni.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2"))), Opacity = 0.6, FontSize = 11, IsTextSelectionEnabled = true });
            adapters.Children.Add(sp);
        }
        root.Children.Add(Ui.Card(adapters, "מתאמי רשת פעילים"));

        var host = new TextBox { Text = "8.8.8.8", Header = "כתובת לבדיקה (Ping)", Width = 240 };
        var ping = new Button { Content = "בדוק" };
        var result = new TextBlock { Opacity = 0.85 };
        ping.Click += async (_, _) =>
        {
            result.Text = "בודק...";
            try
            {
                using var p = new Ping();
                var r = await p.SendPingAsync(host.Text, 3000);
                result.Text = r.Status == IPStatus.Success ? $"הצליח · זמן: {r.RoundtripTime}ms" : $"נכשל: {r.Status}";
            }
            catch (Exception ex) { result.Text = "שגיאה: " + ex.Message; }
        };
        var sp2 = new StackPanel { Spacing = 8 };
        sp2.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Bottom, Children = { host, ping } });
        sp2.Children.Add(result);
        root.Children.Add(Ui.Card(sp2, "בדיקת חיבור"));
    }
}

// ==================== ניקוי מערכת ====================
public sealed class CleanupPage : ToolPage
{
    protected override string ToolId => "cleanup";
    private readonly StackPanel _panel = new() { Spacing = 8 };
    private readonly List<(string label, string path)> _targets = new();

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("ניקוי קבצים זמניים",
            "סריקה של תיקיות זמניות. פעולת המחיקה מדלגת על קבצים שבשימוש — לא יימחק מידע אישי.",
            InfoBarSeverity.Informational));
        _targets.Add(("Temp של המשתמש", Path.GetTempPath()));
        _targets.Add(("Temp של Windows", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")));
        _targets.Add(("מטמון Thumbnails", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Explorer")));
        _targets.Add(("סל המיחזור (דרך הניקוי)", ""));

        var scan = new Button { Content = "סרוק" };
        scan.Click += (_, _) => Scan();
        root.Children.Add(scan);
        root.Children.Add(Ui.Card(_panel, "יעדי ניקוי"));
    }

    private void Scan()
    {
        _panel.Children.Clear();
        foreach (var (label, path) in _targets)
        {
            long size = string.IsNullOrEmpty(path) ? -1 : DirSize(path);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel();
            t.Children.Add(new TextBlock { Text = label, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            t.Children.Add(new TextBlock { Text = size < 0 ? "לחץ לניקוי" : $"{size / 1024d / 1024d:N1} MB", Opacity = 0.7, FontSize = 12 });
            Grid.SetColumn(t, 0);
            var btn = new Button { Content = "נקה" };
            string p = path;
            btn.Click += (_, _) => { if (string.IsNullOrEmpty(p)) RunCleanmgr(); else { CleanDir(p); Scan(); } };
            Grid.SetColumn(btn, 1);
            g.Children.Add(t); g.Children.Add(btn);
            _panel.Children.Add(g);
        }
    }

    private long DirSize(string path)
    {
        try
        {
            if (!Directory.Exists(path)) return 0;
            return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                .Sum(f => { try { return new FileInfo(f).Length; } catch { return 0L; } });
        }
        catch { return 0; }
    }

    private void CleanDir(string path)
    {
        if (!Directory.Exists(path)) return;
        foreach (var f in Directory.EnumerateFiles(path))
            try { File.Delete(f); } catch { }
        foreach (var d in Directory.EnumerateDirectories(path))
            try { Directory.Delete(d, true); } catch { }
    }

    private void RunCleanmgr()
    { try { Process.Start(new ProcessStartInfo("cleanmgr.exe") { UseShellExecute = true }); } catch { } }
}

// ==================== מאתר כפילויות ====================
public sealed class DuplicatesPage : ToolPage
{
    protected override string ToolId => "duplicates";
    private readonly StackPanel _panel = new() { Spacing = 8 };
    private readonly TextBlock _status = new() { Opacity = 0.8 };

    protected override void BuildContent(StackPanel root)
    {
        var pick = new Button { Content = "בחר תיקייה לסריקה" };
        pick.Click += async (_, _) =>
        {
            var f = await PickerHelper.PickFolderAsync();
            if (f != null) await Scan(f.Path);
        };
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { pick, _status } });
        root.Children.Add(Ui.Card(_panel, "קבוצות כפילויות"));
    }

    private async System.Threading.Tasks.Task Scan(string dir)
    {
        _status.Text = "סורק...";
        _panel.Children.Clear();
        var groups = await System.Threading.Tasks.Task.Run(() =>
        {
            var map = new Dictionary<string, List<string>>();
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var fi = new FileInfo(f);
                        if (fi.Length == 0 || fi.Length > 200_000_000) continue;
                        using var fs = File.OpenRead(f);
                        var hash = Convert.ToHexString(SHA256.HashData(fs));
                        if (!map.TryGetValue(hash, out var list)) { list = new(); map[hash] = list; }
                        list.Add(f);
                    }
                    catch { }
                }
            }
            catch { }
            return map.Where(kv => kv.Value.Count > 1).ToList();
        });

        if (groups.Count == 0) { _status.Text = "לא נמצאו כפילויות."; return; }
        _status.Text = $"נמצאו {groups.Count} קבוצות כפילויות.";
        foreach (var g in groups.Take(100))
        {
            var sp = new StackPanel { Spacing = 2 };
            sp.Children.Add(new TextBlock { Text = $"{g.Value.Count} עותקים · {new FileInfo(g.Value[0]).Length / 1024d:N0} KB", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            foreach (var f in g.Value)
                sp.Children.Add(new TextBlock { Text = f, Opacity = 0.65, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
            _panel.Children.Add(Ui.Card(sp));
        }
    }
}

// ==================== כלי זמן ====================
public sealed class TimeToolsPage : ToolPage
{
    protected override string ToolId => "timetools";
    private DispatcherTimer? _timer;
    private readonly TextBlock _clock = new() { FontSize = 40, FontWeight = Microsoft.UI.Text.FontWeights.Bold };
    private readonly TextBlock _stopwatchText = new() { FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly Stopwatch _sw = new();

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Card(_clock, "שעון"));

        var swStart = new Button { Content = "התחל" };
        swStart.Click += (_, _) => _sw.Start();
        var swStop = new Button { Content = "עצור" };
        swStop.Click += (_, _) => _sw.Stop();
        var swReset = new Button { Content = "אפס" };
        swReset.Click += (_, _) => { _sw.Reset(); _stopwatchText.Text = "00:00:00"; };
        var swCard = new StackPanel { Spacing = 8 };
        swCard.Children.Add(_stopwatchText);
        swCard.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { swStart, swStop, swReset } });
        root.Children.Add(Ui.Card(swCard, "שעון עצר"));

        // טיימר / פומודורו
        var minutes = new NumberBox { Header = "דקות", Value = 25, Width = 120, Minimum = 1, Maximum = 180 };
        var timerText = new TextBlock { FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        DateTime? target = null;
        var startTimer = new Button { Content = "התחל טיימר" };
        startTimer.Click += (_, _) => target = DateTime.Now.AddMinutes((double)minutes.Value);
        var pomo = new Button { Content = "פומודורו (25 דק')" };
        pomo.Click += (_, _) => { minutes.Value = 25; target = DateTime.Now.AddMinutes(25); };

        var tCard = new StackPanel { Spacing = 8 };
        tCard.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Bottom, Children = { minutes, startTimer, pomo } });
        tCard.Children.Add(timerText);
        root.Children.Add(Ui.Card(tCard, "טיימר ופומודורו"));

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += async (_, _) =>
        {
            _clock.Text = DateTime.Now.ToString("HH:mm:ss");
            _stopwatchText.Text = _sw.Elapsed.ToString(@"hh\:mm\:ss");
            if (target.HasValue)
            {
                var left = target.Value - DateTime.Now;
                if (left.TotalSeconds <= 0)
                {
                    target = null; timerText.Text = "הזמן נגמר!";
                    await new ContentDialog { Title = "טיימר", Content = "הזמן נגמר!", CloseButtonText = "סגור", XamlRoot = this.XamlRoot }.ShowAsync();
                }
                else timerText.Text = "נותר: " + left.ToString(@"mm\:ss");
            }
        };
        _timer.Start();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    { base.OnNavigatedFrom(e); _timer?.Stop(); }
}

// ==================== עורך Hosts ====================
public sealed class HostsEditorPage : ToolPage
{
    protected override string ToolId => "hosts";
    private string HostsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
    private readonly TextBox _editor = new() { AcceptsReturn = true, Height = 360, TextWrapping = TextWrapping.NoWrap, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), FlowDirection = FlowDirection.LeftToRight };
    private readonly TextBlock _status = new() { Opacity = 0.8 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("עורך קובץ Hosts",
            "עריכת קובץ ה-hosts. שמירה דורשת הרשאות מנהל. לפני כל שמירה נוצר גיבוי אוטומטי.",
            InfoBarSeverity.Warning));
        try { _editor.Text = File.ReadAllText(HostsPath); } catch (Exception ex) { _editor.Text = "שגיאה בקריאה: " + ex.Message; }
        root.Children.Add(Ui.Card(_editor, "תוכן הקובץ"));

        var save = new Button { Content = "שמור (ידרוש הרשאות)" };
        save.Click += (_, _) => Save();
        var reload = new Button { Content = "טען מחדש" };
        reload.Click += (_, _) => { try { _editor.Text = File.ReadAllText(HostsPath); _status.Text = "נטען."; } catch { } };
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { save, reload } });
        root.Children.Add(_status);
    }

    private void Save()
    {
        try
        {
            var backup = Path.Combine(SettingsService.Instance.BackupsDirectory, $"hosts-{DateTime.Now:yyyyMMdd-HHmmss}.bak");
            try { File.Copy(HostsPath, backup, true); } catch { }
            File.WriteAllText(HostsPath, _editor.Text);
            _status.Text = "נשמר בהצלחה. גיבוי: " + Path.GetFileName(backup);
        }
        catch (UnauthorizedAccessException)
        {
            var tmp = Path.Combine(Path.GetTempPath(), "winx_hosts.txt");
            File.WriteAllText(tmp, _editor.Text);
            if (ElevationHelper.RunElevated("cmd.exe", $"/c copy /Y \"{tmp}\" \"{HostsPath}\""))
                _status.Text = "נשלחה בקשת שמירה עם הרשאות מנהל.";
            else _status.Text = "השמירה נכשלה — נדרשות הרשאות מנהל.";
        }
        catch (Exception ex) { _status.Text = "שגיאה: " + ex.Message; }
    }
}

// ==================== צריכת חשמל ====================
public sealed class PowerPage : ToolPage
{
    protected override string ToolId => "power";
    protected override void BuildContent(StackPanel root)
    {
        var plans = new StackPanel { Spacing = 6 };
        try
        {
            var psi = new ProcessStartInfo("powercfg", "/list") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using var p = Process.Start(psi);
            var outp = p!.StandardOutput.ReadToEnd();
            p.WaitForExit();
            foreach (var line in outp.Split('\n').Where(l => l.Contains("GUID")))
            {
                var parts = line.Split(':');
                if (parts.Length < 2) continue;
                var guid = parts[1].Trim().Split(' ')[0];
                var name = line.Contains('(') ? line[(line.IndexOf('(') + 1)..line.LastIndexOf(')')] : guid;
                var active = line.Contains('*');
                var b = new Button { Content = name + (active ? "  (פעיל)" : ""), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Right };
                b.Click += (_, _) => { try { Process.Start(new ProcessStartInfo("powercfg", $"/setactive {guid}") { CreateNoWindow = true, UseShellExecute = false }); } catch { } };
                plans.Children.Add(b);
            }
        }
        catch { plans.Children.Add(new TextBlock { Text = "לא ניתן לקרוא תוכניות צריכה.", Opacity = 0.6 }); }
        root.Children.Add(Ui.Card(plans, "תוכניות צריכת חשמל"));

        var mins = new NumberBox { Header = "דקות עד פעולה", Value = 30, Width = 150 };
        var shutdown = new Button { Content = "תזמן כיבוי" };
        shutdown.Click += (_, _) => Run($"/s /t {(int)mins.Value * 60}");
        var restart = new Button { Content = "תזמן הפעלה מחדש" };
        restart.Click += (_, _) => Run($"/r /t {(int)mins.Value * 60}");
        var cancel = new Button { Content = "בטל תזמון" };
        cancel.Click += (_, _) => Run("/a");
        var sp = new StackPanel { Spacing = 8 };
        sp.Children.Add(mins);
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { shutdown, restart, cancel } });
        root.Children.Add(Ui.Card(sp, "כיבוי / הפעלה מתוזמנים"));
    }

    private void Run(string args)
    { try { Process.Start(new ProcessStartInfo("shutdown.exe", args) { CreateNoWindow = true, UseShellExecute = false }); } catch { } }
}

// ==================== גיבוי ושחזור ====================
public sealed class BackupPage : ToolPage
{
    protected override string ToolId => "backup";
    private readonly StackPanel _panel = new() { Spacing = 6 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("גיבוי ושחזור הגדרות",
            "גיבוי מלא של הגדרות WinX. ניתן לשחזר גרסה קודמת בכל עת — לפני שחזור נוצר גיבוי ביטחון.",
            InfoBarSeverity.Informational));
        var create = new Button { Content = "צור גיבוי חדש" };
        create.Click += (_, _) => { SettingsService.Instance.CreateBackup(); Render(); };
        var openFolder = new Button { Content = "פתח תיקיית גיבויים" };
        openFolder.Click += (_, _) => Process.Start(new ProcessStartInfo { FileName = SettingsService.Instance.BackupsDirectory, UseShellExecute = true });
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { create, openFolder } });
        root.Children.Add(Ui.Card(_panel, "גיבויים קיימים"));
        Render();
    }

    private void Render()
    {
        _panel.Children.Clear();
        var backups = SettingsService.Instance.ListBackups().ToList();
        if (backups.Count == 0) _panel.Children.Add(new TextBlock { Text = "אין גיבויים.", Opacity = 0.6 });
        foreach (var b in backups)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel();
            t.Children.Add(new TextBlock { Text = b.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 12 });
            t.Children.Add(new TextBlock { Text = b.CreationTime.ToString("g") + $" · {b.Length / 1024d:N1} KB", Opacity = 0.6, FontSize = 11 });
            Grid.SetColumn(t, 0);
            var restore = new Button { Content = "שחזר" };
            restore.Click += async (_, _) =>
            {
                if (SettingsService.Instance.RestoreBackup(b.FullName))
                {
                    ThemeService.Instance.Apply();
                    await new ContentDialog { Title = "שוחזר", Content = "ההגדרות שוחזרו בהצלחה.", CloseButtonText = "סגור", XamlRoot = this.XamlRoot }.ShowAsync();
                }
            };
            Grid.SetColumn(restore, 1);
            g.Children.Add(t); g.Children.Add(restore);
            _panel.Children.Add(g);
        }
    }
}

// ==================== מודולים והרחבות ====================
public sealed class ModulesPage : ToolPage
{
    protected override string ToolId => "modules";
    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("ניהול מודולים",
            "הפעלה וכיבוי של כלים. כלי שמושבת יוסתר מהניווט ומהבית. ההגדרה נשמרת ומאפשרת מבנה מודולרי להרחבות עתידיות.",
            InfoBarSeverity.Informational));

        foreach (var cat in ToolRegistry.Instance.Categories)
        {
            var sp = new StackPanel { Spacing = 8 };
            foreach (var tool in ToolRegistry.Instance.InCategory(cat))
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var t = new StackPanel();
                t.Children.Add(new TextBlock { Text = tool.Title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                var req = tool.RequiresElevation ? " · דורש הרשאות מנהל" : "";
                t.Children.Add(new TextBlock { Text = tool.Description + req, Opacity = 0.65, FontSize = 12, TextWrapping = TextWrapping.Wrap });
                Grid.SetColumn(t, 0);
                var ts = new ToggleSwitch { IsOn = SettingsService.Instance.IsModuleEnabled(tool.Id), OnContent = "פעיל", OffContent = "מושבת" };
                ts.Toggled += (_, _) => SettingsService.Instance.SetModuleEnabled(tool.Id, ts.IsOn);
                Grid.SetColumn(ts, 1);
                g.Children.Add(t); g.Children.Add(ts);
                sp.Children.Add(g);
            }
            root.Children.Add(Ui.Card(sp, cat));
        }
    }
}
