using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.Win32;
using WinX.Helpers;

namespace WinX.Views;

// ==================== מנהל תהליכים ====================
public sealed class ProcessManagerPage : ToolPage
{
    protected override string ToolId => "processes";
    private readonly ListView _list = new();
    private readonly TextBox _filter = new() { PlaceholderText = "סינון לפי שם...", Width = 240 };
    private readonly TextBlock _summary = new() { Opacity = 0.7 };

    protected override void BuildContent(StackPanel root)
    {
        var refresh = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new FontIcon { Glyph = "", FontSize = 14 }, new TextBlock { Text = "רענן" } } } };
        refresh.Click += (_, _) => Load();
        var kill = new Button { Content = "סיים תהליך נבחר" };
        kill.Click += async (_, _) => await KillSelected();
        var openLoc = new Button { Content = "פתח מיקום קובץ" };
        openLoc.Click += (_, _) => OpenLocation();

        _filter.TextChanged += (_, _) => Load();

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { refresh, kill, openLoc, _filter } };
        root.Children.Add(bar);
        root.Children.Add(_summary);
        _list.Height = 460;
        _list.SelectionMode = ListViewSelectionMode.Single;
        root.Children.Add(Ui.Card(_list, "תהליכים פעילים"));
        Load();
    }

    private void Load()
    {
        var q = _filter.Text?.Trim() ?? "";
        var items = new List<ProcRow>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (q.Length > 0 && !p.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
                items.Add(new ProcRow
                {
                    Pid = p.Id,
                    Name = p.ProcessName,
                    MemoryMb = p.WorkingSet64 / 1024d / 1024d,
                    Threads = p.Threads.Count
                });
            }
            catch { }
        }
        var ordered = items.OrderByDescending(i => i.MemoryMb).ToList();
        _list.ItemsSource = ordered;
        _list.ItemTemplate = null;
        _list.ItemsSource = ordered.Select(RowUi).ToList();
        _summary.Text = $"{ordered.Count} תהליכים · סך זיכרון מוצג: {ordered.Sum(i => i.MemoryMb):N0} MB";
    }

    private Grid RowUi(ProcRow r)
    {
        var g = new Grid { Tag = r, Padding = new Thickness(4) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        void Add(string text, int col, bool bold = false)
        {
            var tb = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis };
            if (bold) tb.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            Grid.SetColumn(tb, col); g.Children.Add(tb);
        }
        Add(r.Name, 0, true);
        Add("PID " + r.Pid, 1);
        Add($"{r.MemoryMb:N1} MB", 2);
        Add(r.Threads + " חוטים", 3);
        return g;
    }

    private async System.Threading.Tasks.Task KillSelected()
    {
        if (_list.SelectedItem is Grid g && g.Tag is ProcRow r)
        {
            var dlg = new ContentDialog
            {
                Title = "סיום תהליך",
                Content = $"לסיים את {r.Name} (PID {r.Pid})? פעולה זו עלולה לגרום לאובדן נתונים לא שמורים.",
                PrimaryButtonText = "סיים", CloseButtonText = "ביטול",
                DefaultButton = ContentDialogButton.Close, XamlRoot = this.XamlRoot
            };
            if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
            try { Process.GetProcessById(r.Pid).Kill(); Load(); }
            catch (Exception ex)
            {
                await Msg("לא ניתן לסיים את התהליך", ex.Message + "\nייתכן שנדרשות הרשאות מנהל.");
            }
        }
    }

    private void OpenLocation()
    {
        if (_list.SelectedItem is Grid g && g.Tag is ProcRow r)
        {
            try
            {
                var path = Process.GetProcessById(r.Pid).MainModule?.FileName;
                if (!string.IsNullOrEmpty(path))
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
            catch { }
        }
    }

    private System.Threading.Tasks.Task Msg(string title, string body)
        => new ContentDialog { Title = title, Content = body, CloseButtonText = "סגור", XamlRoot = this.XamlRoot }.ShowAsync().AsTask();

    private sealed class ProcRow { public int Pid; public string Name = ""; public double MemoryMb; public int Threads; }
}

// ==================== תוכנות אתחול ====================
public sealed class StartupPage : ToolPage
{
    protected override string ToolId => "startup";
    private readonly StackPanel _container = new() { Spacing = 8 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("ניהול הפעלה אוטומטית",
            "כאן מוצגות התוכנות הנפתחות עם Windows (מפתח Run של המשתמש). ניתן להשבית ולהפעיל בחזרה — הפעולה הפיכה.",
            InfoBarSeverity.Informational));
        root.Children.Add(Ui.Card(_container, "פריטי אתחול (משתמש נוכחי)"));
        Load();
    }

    private void Load()
    {
        _container.Children.Clear();
        var entries = ReadRun(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "פעיל")
            .Concat(ReadRun(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run\DisabledByWinX", "מושבת"))
            .ToList();
        if (entries.Count == 0)
            _container.Children.Add(new TextBlock { Text = "לא נמצאו פריטי אתחול.", Opacity = 0.7 });
        foreach (var e in entries) _container.Children.Add(RowUi(e));
    }

    private IEnumerable<(string name, string cmd, bool enabled)> ReadRun(RegistryKey hive, string path, string state)
    {
        using var key = hive.OpenSubKey(path);
        if (key == null) yield break;
        foreach (var n in key.GetValueNames())
            yield return (n, key.GetValue(n)?.ToString() ?? "", state == "פעיל");
    }

    private Grid RowUi((string name, string cmd, bool enabled) e)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var texts = new StackPanel();
        texts.Children.Add(new TextBlock { Text = e.name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        texts.Children.Add(new TextBlock { Text = e.cmd, Opacity = 0.65, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(texts, 0);
        var ts = new ToggleSwitch { IsOn = e.enabled, OnContent = "פעיל", OffContent = "מושבת" };
        ts.Toggled += (_, _) => ToggleEntry(e.name, e.cmd, ts.IsOn);
        Grid.SetColumn(ts, 1);
        g.Children.Add(texts); g.Children.Add(ts);
        return g;
    }

    private void ToggleEntry(string name, string cmd, bool enable)
    {
        try
        {
            var runPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
            var disPath = runPath + @"\DisabledByWinX";
            if (enable)
            {
                using var run = Registry.CurrentUser.CreateSubKey(runPath);
                run?.SetValue(name, cmd);
                using var dis = Registry.CurrentUser.OpenSubKey(disPath, true);
                dis?.DeleteValue(name, false);
            }
            else
            {
                using var dis = Registry.CurrentUser.CreateSubKey(disPath);
                dis?.SetValue(name, cmd);
                using var run = Registry.CurrentUser.OpenSubKey(runPath, true);
                run?.DeleteValue(name, false);
            }
        }
        catch { }
    }
}

// ==================== שירותי Windows ====================
public sealed class ServicesPage : ToolPage
{
    protected override string ToolId => "services";
    private readonly ListView _list = new() { Height = 460 };
    private readonly TextBox _filter = new() { PlaceholderText = "סינון...", Width = 240 };

    protected override void BuildContent(StackPanel root)
    {
        var refresh = new Button { Content = "רענן" };
        refresh.Click += (_, _) => Load();
        _filter.TextChanged += (_, _) => Load();
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { refresh, _filter } });
        root.Children.Add(Ui.Card(_list, "שירותים"));
        Load();
    }

    private void Load()
    {
        var q = _filter.Text?.Trim() ?? "";
        var rows = new List<Grid>();
        try
        {
            foreach (var sc in System.ServiceProcess.ServiceController.GetServices()
                .OrderBy(s => s.DisplayName))
            {
                if (q.Length > 0 && !sc.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
                rows.Add(RowUi(sc.ServiceName, sc.DisplayName, sc.Status.ToString()));
            }
        }
        catch { }
        _list.ItemsSource = rows;
    }

    private Grid RowUi(string name, string display, string status)
    {
        var g = new Grid { Padding = new Thickness(2) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var texts = new StackPanel();
        texts.Children.Add(new TextBlock { Text = display, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        texts.Children.Add(new TextBlock { Text = $"{name} · {status}", Opacity = 0.65, FontSize = 12 });
        Grid.SetColumn(texts, 0);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var start = new Button { Content = "הפעל" };
        var stop = new Button { Content = "עצור" };
        start.Click += (_, _) => Control(name, true);
        stop.Click += (_, _) => Control(name, false);
        buttons.Children.Add(start); buttons.Children.Add(stop);
        Grid.SetColumn(buttons, 1);
        g.Children.Add(texts); g.Children.Add(buttons);
        return g;
    }

    private void Control(string name, bool start)
    {
        // שליטה בשירותים דורשת הרשאות מנהל — נשתמש ב-sc.exe עם הרמה.
        ElevationHelper.RunElevated("sc.exe", $"{(start ? "start" : "stop")} \"{name}\"");
    }
}

// ==================== משתני סביבה ====================
public sealed class EnvVarsPage : ToolPage
{
    protected override string ToolId => "envvars";
    private readonly StackPanel _userList = new() { Spacing = 6 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("משתני סביבה",
            "עריכת משתני הסביבה של המשתמש. שינוי משתני מערכת (כלל-מחשב) דורש הרשאות מנהל.",
            InfoBarSeverity.Informational));

        var add = new Button { Content = "הוסף משתנה חדש" };
        add.Click += async (_, _) => await AddVar();
        root.Children.Add(add);
        root.Children.Add(Ui.Card(_userList, "משתני המשתמש"));
        Load();
    }

    private void Load()
    {
        _userList.Children.Clear();
        var vars = Environment.GetEnvironmentVariables(EnvironmentVariableTarget.User);
        foreach (System.Collections.DictionaryEntry kv in vars)
            _userList.Children.Add(RowUi(kv.Key.ToString() ?? "", kv.Value?.ToString() ?? ""));
    }

    private Grid RowUi(string name, string value)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var texts = new StackPanel();
        texts.Children.Add(new TextBlock { Text = name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        texts.Children.Add(new TextBlock { Text = value, Opacity = 0.65, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(texts, 0);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var edit = new Button { Content = "ערוך" };
        edit.Click += async (_, _) => await EditVar(name, value);
        var del = new Button { Content = "מחק" };
        del.Click += (_, _) => { Environment.SetEnvironmentVariable(name, null, EnvironmentVariableTarget.User); Load(); };
        btns.Children.Add(edit); btns.Children.Add(del);
        Grid.SetColumn(btns, 1);
        g.Children.Add(texts); g.Children.Add(btns);
        return g;
    }

    private async System.Threading.Tasks.Task AddVar() => await EditVar("", "");

    private async System.Threading.Tasks.Task EditVar(string name, string value)
    {
        var nameBox = new TextBox { Header = "שם", Text = name, IsEnabled = name.Length == 0 };
        var valBox = new TextBox { Header = "ערך", Text = value, AcceptsReturn = true, Height = 100, TextWrapping = TextWrapping.Wrap };
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(nameBox); panel.Children.Add(valBox);
        var dlg = new ContentDialog
        {
            Title = name.Length == 0 ? "משתנה חדש" : "עריכת משתנה",
            Content = panel, PrimaryButtonText = "שמור", CloseButtonText = "ביטול",
            XamlRoot = this.XamlRoot
        };
        if (await dlg.ShowAsync() == ContentDialogResult.Primary && nameBox.Text.Trim().Length > 0)
        {
            Environment.SetEnvironmentVariable(nameBox.Text.Trim(), valBox.Text, EnvironmentVariableTarget.User);
            Load();
        }
    }
}
