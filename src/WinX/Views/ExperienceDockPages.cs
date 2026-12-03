using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

/// <summary>בקר לפתיחה/סגירה של חלון ה-Dock (חייב לרוץ ב-UI thread).</summary>
public static class DockController
{
    private static DockWindow? _win;
    public static bool IsOpen => _win != null;

    public static void Open()
    {
        Close();
        try { _win = new DockWindow(); _win.Activate(); DockService.Instance.SetWindow(_win); }
        catch (Exception ex) { Log.Error("Dock", ex); }
    }

    public static void Close()
    {
        try { _win?.Close(); } catch { }
        _win = null; DockService.Instance.SetWindow(null);
    }

    public static void Refresh() { if (IsOpen) Open(); }

    public static void RestoreOnStartup()
    {
        if (DockService.Instance.Config.Enabled) Open();
    }
}

// ==================== עיצובים (Experiences) ====================
public sealed class ExperiencesPage : ToolPage
{
    protected override string ToolId => "experiences";

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("עיצובים וסביבות",
            "כל עיצוב מיישם שילוב של כוונונים אמיתיים ב-Windows (שורת משימות, ערכת נושא, אפקטים) יחד עם שכבות WinX כמו Dock. זו אינה החלפה מלאה של מערכת ההפעלה, אך שינוי תחושה ומראה משמעותי — וניתן לחזור אחורה בכל רגע.",
            InfoBarSeverity.Informational));

        if (ExperienceService.Instance.HasSnapshot)
        {
            var revert = new Button { Content = "חזור לעיצוב הקודם (שחזור)" };
            revert.Click += async (_, _) =>
            {
                var ok = ExperienceService.Instance.Revert(DockController.Open, DockController.Close);
                await Msg(ok ? "העיצוב הקודם שוחזר. ייתכן שסייר הקבצים יופעל מחדש." : "לא נמצא גיבוי לשחזור.");
            };
            root.Children.Add(revert);
        }

        foreach (var e in ExperienceService.Instance.All)
            root.Children.Add(BuildCard(e));

        // Custom
        var custom = new StackPanel { Spacing = 8 };
        custom.Children.Add(new TextBlock { Text = "Custom Experience", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 16 });
        custom.Children.Add(new TextBlock { Text = "בנה עיצוב אישי: שלב בעצמך את הכוונונים מעמוד \"כוונונים ונוחות\", את ה-Dock ואת ערכת הנושא.", Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
        var goTweaks = new Button { Content = "פתח כוונונים ונוחות" };
        goTweaks.Click += (_, _) => { if (App.MainWindow is MainWindow mw) mw.NavigateToTool("tweaks"); };
        var goDock = new Button { Content = "פתח הגדרות Dock" };
        goDock.Click += (_, _) => { if (App.MainWindow is MainWindow mw) mw.NavigateToTool("dock"); };
        custom.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { goTweaks, goDock } });
        root.Children.Add(Ui.Card(custom));
    }

    private Border BuildCard(ExperienceService.Experience e)
    {
        var sp = new StackPanel { Spacing = 8 };
        sp.Children.Add(new TextBlock { Text = e.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 16 });
        sp.Children.Add(new TextBlock { Text = e.Desc, Opacity = 0.8, TextWrapping = TextWrapping.Wrap });

        var preview = new Button { Content = "תצוגה מקדימה" };
        preview.Click += async (_, _) =>
        {
            var txt = "העיצוב יבצע:\n• " + string.Join("\n• ", e.Notes) +
                      $"\n\nערכת נושא: {Heb(e.Theme)} · רקע: {e.Backdrop}" +
                      (e.DockEnabled ? $"\n• מפעיל Dock ({e.DockPosition})" : "");
            await Msg(txt, e.Name);
        };
        var apply = new Button { Content = "החל עיצוב", Style = Accent() };
        apply.Click += async (_, _) =>
        {
            if (!await Confirm($"להחיל את '{e.Name}'? שורת המשימות תתעדכן (ייתכן הפעלה מחדש של סייר הקבצים). ניתן לחזור אחורה בכל עת."))
                return;
            ExperienceService.Instance.Apply(e, DockController.Open, DockController.Close);
            await Msg("העיצוב הוחל. אם חלק מהשינויים אינם מוצגים מיד, המתן לסיום הטעינה מחדש של סייר הקבצים.");
        };
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { preview, apply } });
        return Ui.Card(sp);
    }

    private static string Heb(string t) => t switch { "Dark" => "כהה", "Light" => "בהיר", _ => "לפי המערכת" };
    private static Style? Accent() => Application.Current.Resources.TryGetValue("AccentButtonStyle", out var s) ? s as Style : null;

    private System.Threading.Tasks.Task Msg(string m, string title = "WinX")
        => new ContentDialog { Title = title, Content = new TextBlock { Text = m, TextWrapping = TextWrapping.Wrap }, CloseButtonText = "סגור", XamlRoot = XamlRoot }.ShowAsync().AsTask();
    private async System.Threading.Tasks.Task<bool> Confirm(string m)
        => await new ContentDialog { Title = "אישור", Content = new TextBlock { Text = m, TextWrapping = TextWrapping.Wrap }, PrimaryButtonText = "החל", CloseButtonText = "ביטול", XamlRoot = XamlRoot }.ShowAsync() == ContentDialogResult.Primary;
}

// ==================== Dock ====================
public sealed class DockPage : ToolPage
{
    protected override string ToolId => "dock";
    private readonly StackPanel _items = new() { Spacing = 6 };

    protected override void BuildContent(StackPanel root)
    {
        var cfg = DockService.Instance.Config;
        root.Children.Add(Ui.Info("Dock צף",
            "סרגל צף תמיד-מעל עם אייקוני התוכנות האמיתיים. ניתן למקם בכל קצה מסך ולפתוח בלחיצה.",
            InfoBarSeverity.Informational));

        var enabled = new ToggleSwitch { Header = "הפעל Dock", IsOn = cfg.Enabled, OnContent = "פעיל", OffContent = "כבוי" };
        enabled.Toggled += (_, _) =>
        {
            cfg.Enabled = enabled.IsOn; DockService.Instance.Save();
            if (cfg.Enabled) DockController.Open(); else DockController.Close();
        };

        var pos = new ComboBox { Header = "מיקום", MinWidth = 160 };
        pos.Items.Add("תחתון"); pos.Items.Add("עליון"); pos.Items.Add("שמאל"); pos.Items.Add("ימין");
        pos.SelectedIndex = cfg.Position switch { "top" => 1, "left" => 2, "right" => 3, _ => 0 };
        pos.SelectionChanged += (_, _) =>
        {
            cfg.Position = pos.SelectedIndex switch { 1 => "top", 2 => "left", 3 => "right", _ => "bottom" };
            DockService.Instance.Save(); DockController.Refresh();
        };

        var size = new Slider { Header = "גודל אייקונים", Minimum = 28, Maximum = 72, Value = cfg.IconSize, Width = 240 };
        size.ValueChanged += (_, e) => { cfg.IconSize = (int)e.NewValue; DockService.Instance.Save(); DockController.Refresh(); };

        var opacity = new Slider { Header = "שקיפות רקע (%)", Minimum = 20, Maximum = 100, Value = cfg.Opacity, Width = 240 };
        opacity.ValueChanged += (_, e) => { cfg.Opacity = (int)e.NewValue; DockService.Instance.Save(); DockController.Refresh(); };

        root.Children.Add(Ui.Card(new StackPanel { Spacing = 12, Children = { enabled, pos, size, opacity } }, "הגדרות Dock"));

        var magnify = new ToggleSwitch { Header = "הגדלה בריחוף (סגנון macOS)", IsOn = cfg.Magnify };
        magnify.Toggled += (_, _) => { cfg.Magnify = magnify.IsOn; DockService.Instance.Save(); DockController.Refresh(); };
        var dots = new ToggleSwitch { Header = "מחוון אפליקציה פעילה", IsOn = cfg.ShowRunningDots };
        dots.Toggled += (_, _) => { cfg.ShowRunningDots = dots.IsOn; DockService.Instance.Save(); DockController.Refresh(); };
        var launcher = new ToggleSwitch { Header = "כפתור פתיחת WinX בקצה", IsOn = cfg.ShowLauncher };
        launcher.Toggled += (_, _) => { cfg.ShowLauncher = launcher.IsOn; DockService.Instance.Save(); DockController.Refresh(); };
        var accent = new TextBox { Header = "צבע הדגשה (HEX)", Text = cfg.Accent, Width = 160 };
        accent.TextChanged += (_, _) => { cfg.Accent = accent.Text.Trim(); DockService.Instance.Save(); };
        var apply = new Button { Content = "החל עיצוב" };
        apply.Click += (_, _) => DockController.Refresh();
        root.Children.Add(Ui.Card(new StackPanel { Spacing = 12, Children = { magnify, dots, launcher, accent, apply } }, "עיצוב והתנהגות"));

        var add = new Button { Content = "הוסף תוכנה ל-Dock" };
        add.Click += async (_, _) =>
        {
            var f = await PickerHelper.PickFilesAsync(".exe", ".lnk");
            foreach (var file in f) if (!cfg.Items.Contains(file.Path)) cfg.Items.Add(file.Path);
            DockService.Instance.Save(); RenderItems(); DockController.Refresh();
        };
        root.Children.Add(add);
        root.Children.Add(Ui.Card(_items, "פריטי ה-Dock"));
        RenderItems();
    }

    private void RenderItems()
    {
        _items.Children.Clear();
        var cfg = DockService.Instance.Config;
        if (cfg.Items.Count == 0) _items.Children.Add(new TextBlock { Text = "אין פריטים.", Opacity = 0.6 });
        foreach (var it in cfg.Items.ToList())
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new TextBlock { Text = System.IO.Path.GetFileName(it), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(t, 0);
            var del = new Button { Content = "הסר" };
            del.Click += (_, _) => { cfg.Items.Remove(it); DockService.Instance.Save(); RenderItems(); DockController.Refresh(); };
            Grid.SetColumn(del, 1);
            g.Children.Add(t); g.Children.Add(del);
            _items.Children.Add(g);
        }
    }
}
