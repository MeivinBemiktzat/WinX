using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Windowing;
using Microsoft.Win32;
using Windows.UI;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

// ==================== פתקים צפים ====================
public sealed class NotesPage : ToolPage
{
    protected override string ToolId => "notes";
    private sealed class Note { public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Text { get; set; } = ""; }
    private readonly List<Note> _notes = new();
    private readonly StackPanel _panel = new() { Spacing = 8 };
    private string File_ => Path.Combine(SettingsService.Instance.DataDirectory, "notes.json");

    protected override void BuildContent(StackPanel root)
    {
        Load();
        var add = new Button { Content = "פתק חדש" };
        add.Click += (_, _) => { _notes.Add(new Note { Text = "פתק חדש" }); Save(); Render(); };
        root.Children.Add(add);
        root.Children.Add(Ui.Card(_panel, "הפתקים שלי"));
        Render();
    }

    private void Render()
    {
        _panel.Children.Clear();
        if (_notes.Count == 0) _panel.Children.Add(new TextBlock { Text = "אין פתקים עדיין.", Opacity = 0.6 });
        foreach (var n in _notes)
        {
            var box = new TextBox { Text = n.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 70 };
            box.TextChanged += (_, _) => { n.Text = box.Text; Save(); };
            var floatBtn = new Button { Content = "פתח כחלון צף" };
            floatBtn.Click += (_, _) => OpenFloating(n);
            var del = new Button { Content = "מחק" };
            del.Click += (_, _) => { _notes.Remove(n); Save(); Render(); };
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { floatBtn, del } };
            var card = new StackPanel { Spacing = 6, Children = { box, bar } };
            _panel.Children.Add(Ui.Card(card));
        }
    }

    private void OpenFloating(Note n)
    {
        var w = new Window { Title = "פתק" };
        var tb = new TextBox
        {
            Text = n.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            BorderThickness = new Thickness(0), Margin = new Thickness(8),
            VerticalAlignment = VerticalAlignment.Stretch
        };
        tb.TextChanged += (_, _) => { n.Text = tb.Text; Save(); };
        var grid = new Grid { FlowDirection = FlowDirection.RightToLeft, Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Color.FromArgb(255, 255, 247, 194)) };
        grid.Children.Add(tb);
        w.Content = grid;
        try
        {
            w.AppWindow.Resize(new Windows.Graphics.SizeInt32(280, 240));
            if (w.AppWindow.Presenter is OverlappedPresenter p) { p.IsAlwaysOnTop = true; p.IsMaximizable = false; }
        }
        catch { }
        w.Activate();
    }

    private void Load() { try { if (File.Exists(File_)) { var l = JsonSerializer.Deserialize<List<Note>>(File.ReadAllText(File_)); if (l != null) { _notes.Clear(); _notes.AddRange(l); } } } catch { } }
    private void Save() { try { File.WriteAllText(File_, JsonSerializer.Serialize(_notes)); } catch { } }
}

// ==================== ערכות נושא ואפקטים ====================
public sealed class ThemePage : ToolPage
{
    protected override string ToolId => "theme";
    protected override void BuildContent(StackPanel root)
    {
        var s = SettingsService.Instance;
        var theme = new ComboBox { MinWidth = 200 };
        theme.Items.Add("לפי המערכת"); theme.Items.Add("בהיר"); theme.Items.Add("כהה");
        theme.SelectedIndex = s.Settings.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
        theme.SelectionChanged += (_, _) => { s.Settings.Theme = theme.SelectedIndex switch { 1 => "Light", 2 => "Dark", _ => "System" }; s.Save(); ThemeService.Instance.ApplyTheme(); };

        var backdrop = new ComboBox { MinWidth = 200 };
        backdrop.Items.Add("Mica"); backdrop.Items.Add("Mica Alt"); backdrop.Items.Add("Acrylic (טשטוש)"); backdrop.Items.Add("ללא");
        backdrop.SelectedIndex = s.Settings.BackdropMaterial switch { "MicaAlt" => 1, "Acrylic" => 2, "None" => 3, _ => 0 };
        backdrop.SelectionChanged += (_, _) => { s.Settings.BackdropMaterial = backdrop.SelectedIndex switch { 1 => "MicaAlt", 2 => "Acrylic", 3 => "None", _ => "Mica" }; s.Save(); ThemeService.Instance.ApplyBackdrop(); };

        var anim = new ToggleSwitch { Header = "אנימציות ומעברים", IsOn = s.Settings.AnimationsEnabled };
        anim.Toggled += (_, _) => { s.Settings.AnimationsEnabled = anim.IsOn; s.Save(); };

        var card = new StackPanel { Spacing = 12 };
        card.Children.Add(LabeledRow("ערכת נושא", theme));
        card.Children.Add(LabeledRow("חומר רקע ושקיפות", backdrop));
        card.Children.Add(anim);
        root.Children.Add(Ui.Card(card, "מראה התוכנה"));

        root.Children.Add(Ui.Info("אפקטי שקיפות וטשטוש",
            "Mica ו-Acrylic הם אפקטי הרקע המקוריים של Windows 11. במערכות Windows 10 ישנות יותר ייתכן שחלקם לא יוצגו — במקרה כזה בחר \"ללא\".",
            InfoBarSeverity.Informational));
    }

    private static Grid LabeledRow(string label, UIElement c)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var t = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(t, 0); Grid.SetColumn(c, 1);
        g.Children.Add(t); g.Children.Add((FrameworkElement)c);
        return g;
    }
}

// ==================== סביבות עבודה ====================
public sealed class WorkspacesPage : ToolPage
{
    protected override string ToolId => "workspaces";
    private sealed class Workspace { public string Name { get; set; } = ""; public List<string> Apps { get; set; } = new(); }
    private readonly List<Workspace> _list = new();
    private readonly StackPanel _panel = new() { Spacing = 8 };
    private string File_ => Path.Combine(SettingsService.Instance.DataDirectory, "workspaces.json");

    protected override void BuildContent(StackPanel root)
    {
        Load();
        root.Children.Add(Ui.Info("סביבות עבודה",
            "הגדר קבוצת תוכנות/קבצים ופתח את כולם יחד בלחיצה אחת — למשל סביבת \"לימוד\" או \"עבודה\".",
            InfoBarSeverity.Informational));
        var nameBox = new TextBox { PlaceholderText = "שם סביבה חדשה", Width = 240 };
        var add = new Button { Content = "צור סביבה" };
        add.Click += (_, _) => { if (nameBox.Text.Trim().Length > 0) { _list.Add(new Workspace { Name = nameBox.Text.Trim() }); nameBox.Text = ""; Save(); Render(); } };
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { nameBox, add } });
        root.Children.Add(Ui.Card(_panel, "הסביבות שלי"));
        Render();
    }

    private void Render()
    {
        _panel.Children.Clear();
        if (_list.Count == 0) _panel.Children.Add(new TextBlock { Text = "אין סביבות עדיין.", Opacity = 0.6 });
        foreach (var w in _list)
        {
            var header = new TextBlock { Text = w.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 15 };
            var appsText = new TextBlock { Text = w.Apps.Count == 0 ? "אין פריטים" : string.Join("\n", w.Apps), Opacity = 0.7, FontSize = 12, TextWrapping = TextWrapping.Wrap };
            var pathBox = new TextBox { PlaceholderText = "נתיב לתוכנה/קובץ", Width = 300 };
            var addApp = new Button { Content = "הוסף" };
            addApp.Click += (_, _) => { if (pathBox.Text.Trim().Length > 0) { w.Apps.Add(pathBox.Text.Trim()); Save(); Render(); } };
            var launch = new Button { Content = "פתח הכול" };
            launch.Click += (_, _) => Launch(w);
            var del = new Button { Content = "מחק סביבה" };
            del.Click += (_, _) => { _list.Remove(w); Save(); Render(); };
            var card = new StackPanel { Spacing = 8 };
            card.Children.Add(header); card.Children.Add(appsText);
            card.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { pathBox, addApp } });
            card.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { launch, del } });
            _panel.Children.Add(Ui.Card(card));
        }
    }

    private void Launch(Workspace w)
    {
        foreach (var a in w.Apps)
            try { Process.Start(new ProcessStartInfo(a) { UseShellExecute = true }); } catch { }
    }

    private void Load() { try { if (File.Exists(File_)) { var l = JsonSerializer.Deserialize<List<Workspace>>(File.ReadAllText(File_)); if (l != null) { _list.Clear(); _list.AddRange(l); } } } catch { } }
    private void Save() { try { File.WriteAllText(File_, JsonSerializer.Serialize(_list)); } catch { } }
}

// ==================== שורת המשימות ותפריט התחל ====================
public sealed class TaskbarPage : ToolPage
{
    protected override string ToolId => "taskbar";
    private const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string Search = @"Software\Microsoft\Windows\CurrentVersion\Search";

    protected override void BuildContent(StackPanel root)
    {
        bool win11 = Environment.OSVersion.Version.Build >= 22000;
        root.Children.Add(Ui.Info("כוונוני שורת משימות",
            "כל הכוונונים נכתבים לרישום של המשתמש הנוכחי וניתנים לביטול. חלקם מצריכים הפעלה מחדש של סייר הקבצים.",
            InfoBarSeverity.Informational));

        var card = new StackPanel { Spacing = 10 };
        card.Children.Add(RegToggle("הצגת שניות בשעון", Adv, "ShowSecondsInSystemClock"));
        card.Children.Add(RegToggle("הסתרת לחצן \"תצוגת משימות\"", Adv, "ShowTaskViewButton", invert: true));
        if (win11)
        {
            card.Children.Add(RegToggle("יישור שורת המשימות לשמאל (0) במקום מרכז", Adv, "TaskbarAl", invert: true));
            card.Children.Add(RegToggle("הסתרת לחצן Widgets", Adv, "TaskbarDa", invert: true));
        }
        else
        {
            card.Children.Add(RegToggle("שורת משימות קטנה", Adv, "TaskbarSmallIcons"));
        }
        root.Children.Add(Ui.Card(card, "שורת המשימות"));

        var restart = new Button { Content = "החל שינויים (הפעל מחדש את סייר הקבצים)" };
        restart.Click += (_, _) => RestartExplorer();
        root.Children.Add(restart);
    }

    private ToggleSwitch RegToggle(string label, string path, string name, bool invert = false)
    {
        int cur = ReadDword(path, name);
        bool on = invert ? cur == 0 : cur == 1;
        var ts = new ToggleSwitch { Header = label, IsOn = on };
        ts.Toggled += (_, _) =>
        {
            int val = invert ? (ts.IsOn ? 0 : 1) : (ts.IsOn ? 1 : 0);
            WriteDword(path, name, val);
        };
        return ts;
    }

    private int ReadDword(string path, string name)
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(path); return (int)(k?.GetValue(name) ?? 0); }
        catch { return 0; }
    }

    private void WriteDword(string path, string name, int val)
    {
        try { using var k = Registry.CurrentUser.CreateSubKey(path); k?.SetValue(name, val, RegistryValueKind.DWord); } catch { }
    }

    private void RestartExplorer()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("explorer")) p.Kill();
            Process.Start("explorer.exe");
        }
        catch { }
    }
}
