using System;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

public sealed class SettingsPage : Page
{
    private readonly SettingsService _s = SettingsService.Instance;

    public SettingsPage()
    {
        this.Loaded += (_, _) => Build();
    }

    private void Build()
    {
        var root = Ui.PageRoot("הגדרות", "העדפות כלליות של WinX. כל שינוי נשמר מיידית לקובץ JSON.", "");

        // מראה
        var themeCombo = new ComboBox { MinWidth = 200 };
        themeCombo.Items.Add("לפי המערכת"); themeCombo.Items.Add("בהיר"); themeCombo.Items.Add("כהה");
        themeCombo.SelectedIndex = _s.Settings.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
        themeCombo.SelectionChanged += (_, _) =>
        {
            _s.Settings.Theme = themeCombo.SelectedIndex switch { 1 => "Light", 2 => "Dark", _ => "System" };
            _s.Save(); ThemeService.Instance.ApplyTheme();
        };

        var backdropCombo = new ComboBox { MinWidth = 200 };
        backdropCombo.Items.Add("Mica"); backdropCombo.Items.Add("Mica Alt"); backdropCombo.Items.Add("Acrylic"); backdropCombo.Items.Add("ללא");
        backdropCombo.SelectedIndex = _s.Settings.BackdropMaterial switch { "MicaAlt" => 1, "Acrylic" => 2, "None" => 3, _ => 0 };
        backdropCombo.SelectionChanged += (_, _) =>
        {
            _s.Settings.BackdropMaterial = backdropCombo.SelectedIndex switch { 1 => "MicaAlt", 2 => "Acrylic", 3 => "None", _ => "Mica" };
            _s.Save(); ThemeService.Instance.ApplyBackdrop();
        };

        root.Children.Add(Group("מראה",
            Row("ערכת נושא", themeCombo),
            Row("חומר רקע (שקיפות/טשטוש)", backdropCombo)));

        // התנהגות
        root.Children.Add(Group("התנהגות",
            Toggle("אנימציות ומעברים", _s.Settings.AnimationsEnabled, v => { _s.Settings.AnimationsEnabled = v; _s.Save(); }),
            Toggle("בקשת אישור לפני שינויי מערכת", _s.Settings.ConfirmSystemChanges, v => { _s.Settings.ConfirmSystemChanges = v; _s.Save(); }),
            Toggle("סגירה למגש המערכת (שמירה על קיצורים וסביבות פעילים)", _s.Settings.CloseToTray, v => { _s.Settings.CloseToTray = v; _s.Save(); }),
            Toggle("יצירת נקודת שחזור לפני שינוי משמעותי", _s.Settings.CreateRestorePoints, v => { _s.Settings.CreateRestorePoints = v; _s.Save(); }),
            Toggle("הפעלת WinX עם הפעלת Windows", _s.Settings.RunAtStartup, v => { _s.Settings.RunAtStartup = v; _s.Save(); StartupHelper.SetSelfStartup(v); })));

        // הרשאות
        var elevBtn = new Button { Content = ElevationHelper.IsElevated ? "התוכנה פועלת כמנהל" : "הפעל מחדש כמנהל" };
        elevBtn.IsEnabled = !ElevationHelper.IsElevated;
        elevBtn.Click += (_, _) => { if (ElevationHelper.RelaunchAsAdmin()) Microsoft.UI.Xaml.Application.Current.Exit(); };
        root.Children.Add(Group("הרשאות", Row("הרשאות מנהל (לכלים מתקדמים)", elevBtn)));

        // נתונים
        var openBtn = new Button { Content = "פתח תיקיית נתונים" };
        openBtn.Click += (_, _) => Process.Start(new ProcessStartInfo { FileName = _s.RootDirectory, UseShellExecute = true });
        var backupBtn = new Button { Content = "גבה הגדרות עכשיו" };
        var backupInfo = new TextBlock { Opacity = 0.7 };
        backupBtn.Click += (_, _) => { var f = _s.CreateBackup(); backupInfo.Text = "נשמר: " + System.IO.Path.GetFileName(f); };
        var resetBtn = new Button { Content = "אפס הגדרות לברירת מחדל" };
        resetBtn.Click += async (_, _) =>
        {
            var dlg = new ContentDialog
            {
                Title = "איפוס הגדרות",
                Content = "לאפס את כל ההגדרות? ייווצר גיבוי אוטומטי לפני האיפוס.",
                PrimaryButtonText = "אפס", CloseButtonText = "ביטול",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot
            };
            if (await dlg.ShowAsync() == ContentDialogResult.Primary)
            {
                _s.ResetToDefaults();
                ThemeService.Instance.Apply();
            }
        };
        root.Children.Add(Group("נתונים וגיבוי",
            Row("מיקום קבצי ההגדרות", openBtn),
            Row("גיבוי ידני", backupBtn),
            backupInfo,
            Row("איפוס", resetBtn)));

        var about = new Button { Content = "פתח עמוד אודות" };
        about.Click += (_, _) => { if (App.MainWindow is MainWindow mw) mw.ShowPage(typeof(AboutPage)); };
        root.Children.Add(about);

        Content = Ui.Scroll(root);
    }

    private static Border Group(string title, params UIElement[] rows)
    {
        var sp = new StackPanel { Spacing = 10 };
        foreach (var r in rows) sp.Children.Add(r);
        return Ui.Card(sp, title);
    }

    private static Grid Row(string label, FrameworkElement control)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var t = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(t, 0);
        Grid.SetColumn(control, 1);
        g.Children.Add(t); g.Children.Add(control);
        return g;
    }

    private static ToggleSwitch Toggle(string label, bool value, Action<bool> onChange)
    {
        var ts = new ToggleSwitch { Header = label, IsOn = value };
        ts.Toggled += (_, _) => onChange(ts.IsOn);
        return ts;
    }
}
