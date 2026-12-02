using System;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinX.Helpers;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

// ===================== חלון מארח לווידג'ט =====================
public sealed class WidgetHostWindow : Window
{
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    private const uint WM_NCLBUTTONDOWN = 0xA1;

    private readonly WidgetInstance _inst;

    public WidgetHostWindow(WidgetInstance inst)
    {
        _inst = inst;
        Title = inst.Title;
        Build();
        Configure();
    }

    private void Build()
    {
        var def = WidgetCatalog.ById(_inst.TypeId);
        FrameworkElement content;
        try { content = def?.Build(_inst, true) ?? new TextBlock { Text = "ווידג'ט לא ידוע" }; }
        catch (Exception ex) { Log.Error("Widgets", ex); content = new TextBlock { Text = "שגיאה" }; }

        var title = new TextBlock { Text = string.IsNullOrWhiteSpace(_inst.Title) ? def?.Name ?? "" : _inst.Title, FontSize = 12, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        var edit = new Button { Content = new FontIcon { Glyph = "", FontSize = 11 }, Width = 28, Height = 24, Padding = new Thickness(0), Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0) };
        edit.Click += async (_, _) => { if (Content is FrameworkElement fe) await WidgetEditor.ShowAsync(fe.XamlRoot, _inst, () => { Build(); Configure(); }); };
        var close = new Button { Content = new FontIcon { Glyph = "", FontSize = 11 }, Width = 28, Height = 24, Padding = new Thickness(0), Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0) };
        close.Click += (_, _) => { WidgetService.Instance.Remove(_inst.InstanceId); WidgetService.Instance.UnregisterWindow(_inst.InstanceId); this.Close(); };

        var header = new Grid { Height = 26, Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(title, 0);
        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        btns.Children.Add(edit); btns.Children.Add(close);
        Grid.SetColumn(btns, 1);
        header.Children.Add(title); header.Children.Add(btns);
        header.PointerPressed += (s, e) =>
        {
            try { var p = e.GetCurrentPoint((UIElement)s); if (!p.Properties.IsLeftButtonPressed) return; var h = WinRT.Interop.WindowNative.GetWindowHandle(this); ReleaseCapture(); SendMessage(h, WM_NCLBUTTONDOWN, new IntPtr(2), IntPtr.Zero); } catch { }
        };

        var card = StyleChrome(_inst.Get("style", "glass"), _inst.Accent);
        card.Padding = new Thickness(10);
        card.Child = content;

        var root = new Grid { FlowDirection = FlowDirection.RightToLeft };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0); Grid.SetRow(card, 1);
        root.Children.Add(header); root.Children.Add(card);
        try { SystemBackdrop = new DesktopAcrylicBackdrop(); } catch { }
        Content = root;
    }

    private void Configure()
    {
        try
        {
            if (AppWindow.Presenter is OverlappedPresenter p)
            {
                p.SetBorderAndTitleBar(false, false);
                p.IsAlwaysOnTop = false; p.IsResizable = true; p.IsMaximizable = false; p.IsMinimizable = false;
            }
            AppWindow.IsShownInSwitchers = false;
            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32((int)_inst.X, (int)_inst.Y, _inst.Width, _inst.Height + 26));
            AppWindow.Changed += (s, e) =>
            {
                if (e.DidPositionChange || e.DidSizeChange)
                {
                    try { _inst.X = AppWindow.Position.X; _inst.Y = AppWindow.Position.Y; _inst.Width = AppWindow.Size.Width; _inst.Height = Math.Max(60, AppWindow.Size.Height - 26); WidgetService.Instance.Save(); } catch { }
                }
            };

            // שכבת שולחן עבודה: מתחת לחלונות רגילים (לא Topmost מתחזה).
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var mode = SettingsService.Instance.GetToolSetting("widgets", "layer", "desktop");
            bool embedded = false;
            if (mode == "behind") embedded = DesktopLayer.TryEmbedBehindIcons(hwnd);
            if (!embedded) DesktopLayer.SendToDesktop(hwnd);
        }
        catch (Exception ex) { Log.Error("Widgets", ex); }
    }

    private static Border StyleChrome(string style, string accentHex)
    {
        Color Hex(string h) { try { h = h.TrimStart('#'); return Color.FromArgb(255, Convert.ToByte(h[..2], 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16)); } catch { return Colors.DodgerBlue; } }
        var accent = Hex(accentHex);
        return style switch
        {
            "minimal" => new Border { Background = new SolidColorBrush(Color.FromArgb(160, 20, 20, 24)), BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(10) },
            "neon" => new Border { Background = new SolidColorBrush(Color.FromArgb(220, 10, 10, 16)), BorderBrush = new SolidColorBrush(accent), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(12) },
            "fluent" => new Border { Background = new SolidColorBrush(Color.FromArgb(210, 40, 40, 48)), BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) },
            "elegant" => new Border { Background = new SolidColorBrush(Color.FromArgb(225, 24, 22, 30)), BorderBrush = new SolidColorBrush(Color.FromArgb(90, 212, 175, 55)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16) },
            _ => new Border { Background = new SolidColorBrush(Color.FromArgb(185, 32, 32, 40)), BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16) }, // glass
        };
    }
}

// ===================== בקר ווידג'טים =====================
public static class WidgetController
{
    public static void Open(WidgetInstance inst)
    {
        try
        {
            if (WidgetService.Instance.GetWindow(inst.InstanceId) is WidgetHostWindow existing) { existing.Activate(); return; }
            var w = new WidgetHostWindow(inst);
            WidgetService.Instance.RegisterWindow(inst.InstanceId, w);
            w.Closed += (_, _) => WidgetService.Instance.UnregisterWindow(inst.InstanceId);
            w.Activate();
        }
        catch (Exception ex) { Log.Error("Widgets", ex); }
    }

    public static void Close(string instanceId)
    {
        if (WidgetService.Instance.GetWindow(instanceId) is WidgetHostWindow w) { try { w.Close(); } catch { } }
        WidgetService.Instance.UnregisterWindow(instanceId);
    }

    public static void RestoreAll()
    {
        foreach (var inst in WidgetService.Instance.Instances.ToList())
            Open(inst);
    }

    public static void HideAll()
    {
        foreach (var id in WidgetService.Instance.OpenIds.ToList())
            Close(id);
    }
}

// ===================== עורך ווידג'ט =====================
public static class WidgetEditor
{
    public static async System.Threading.Tasks.Task ShowAsync(XamlRoot root, WidgetInstance inst, Action onSaved)
    {
        var title = new TextBox { Header = "כותרת", Text = inst.Title };
        var accent = new TextBox { Header = "צבע הדגשה (HEX)", Text = inst.Accent, Width = 160 };
        var styleCombo = new ComboBox { Header = "סגנון עיצוב", MinWidth = 160 };
        string[] styles = { "glass", "minimal", "neon", "fluent", "elegant" };
        string[] styleNames = { "Glass", "Minimal", "Neon", "Fluent", "Elegant" };
        foreach (var sn in styleNames) styleCombo.Items.Add(sn);
        styleCombo.SelectedIndex = Math.Max(0, Array.IndexOf(styles, inst.Get("style", "glass")));
        var cfg = new TextBox
        {
            Header = "הגדרות מתקדמות (key=value בכל שורה)",
            Text = string.Join("\n", inst.Config.Where(kv => kv.Key != "style").Select(kv => $"{kv.Key}={kv.Value}")),
            AcceptsReturn = true, Height = 140, TextWrapping = TextWrapping.Wrap
        };
        var hint = HintFor(inst.TypeId);
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(title);
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { accent, styleCombo } });
        if (hint != null) panel.Children.Add(new TextBlock { Text = hint, Opacity = 0.7, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(cfg);

        var dlg = new ContentDialog { Title = "עריכת ווידג'ט", Content = panel, PrimaryButtonText = "שמור", CloseButtonText = "ביטול", XamlRoot = root };
        if (await dlg.ShowAsync() == ContentDialogResult.Primary)
        {
            inst.Title = title.Text;
            inst.Accent = accent.Text.Trim();
            inst.Config.Clear();
            foreach (var line in cfg.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) inst.Config[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }
            inst.Config["style"] = styles[Math.Max(0, styleCombo.SelectedIndex)];
            WidgetService.Instance.Save();
            onSaved();
        }
    }

    private static string? HintFor(string type) => type switch
    {
        "countdown" => "מפתחות: date=2026-12-31, label=שם האירוע",
        "label" or "banner" => "מפתח: text=הטקסט להצגה",
        "world_clock" => "מפתח: offset=מספר שעות מ-UTC (למשל 2)",
        "quick_launch" => "מפתח: apps= נתיב בכל שורה (השתמש ב-\\n)",
        "folder_shortcut" => "מפתחות: path=נתיב תיקייה, label=כיתוב",
        "image_frame" => "מפתח: path=נתיב לתמונה",
        "random_picker" => "מפתח: options= אפשרות בכל שורה",
        "temp_manual" => "מפתחות: temp=20, city=עיר",
        "progress_ring" => "מפתח: pct=אחוז (0-100)",
        "pomodoro" or "timer_simple" => "מפתח: minutes=25",
        _ => null
    };
}

// ===================== עמוד הגלריה =====================
public sealed class WidgetsPage : ToolPage
{
    protected override string ToolId => "widgets";
    private readonly StackPanel _active = new() { Spacing = 6 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("ווידג'טים לשולחן העבודה",
            "למעלה מ-50 ווידג'טים צפים ואינטראקטיביים. לחץ \"הוסף לשולחן\" כדי למקם ווידג'ט (גרירה להזזה, עריכה והתאמה אישית). ניתן ליצור גם ווידג'ט מותאם אישית.",
            InfoBarSeverity.Informational));

        var custom = new Button { Content = "צור ווידג'ט מותאם אישית", Style = Accent() };
        custom.Click += async (_, _) => await CreateCustom();
        var hideAll = new Button { Content = "הסתר הכול" };
        hideAll.Click += (_, _) => WidgetController.HideAll();
        var showAll = new Button { Content = "הצג הכול" };
        showAll.Click += (_, _) => WidgetController.RestoreAll();
        var layer = new ComboBox { MinWidth = 220, Header = "שכבת תצוגה" };
        layer.Items.Add("שכבת שולחן עבודה (מומלץ)"); layer.Items.Add("מאחורי אייקונים (ניסיוני)");
        layer.SelectedIndex = SettingsService.Instance.GetToolSetting("widgets", "layer", "desktop") == "behind" ? 1 : 0;
        layer.SelectionChanged += (_, _) => SettingsService.Instance.SetToolSetting("widgets", "layer", layer.SelectedIndex == 1 ? "behind" : "desktop");
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Bottom, Children = { custom, hideAll, showAll, layer } });
        root.Children.Add(Ui.Info("שילוב בשולחן העבודה",
            "הווידג'טים יושבים בשכבת שולחן העבודה (מתחת לחלונות רגילים), ללא מסגרת וללא גניבת פוקוס. מצב \"מאחורי אייקונים\" הוא ניסיוני ותלוי בגרסת Windows; אם אינו יציב, השתמש בשכבת שולחן העבודה.",
            InfoBarSeverity.Informational));

        root.Children.Add(new TextBlock { Text = "ווידג'טים פעילים", FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        root.Children.Add(Ui.Card(_active));
        RenderActive();

        foreach (var cat in WidgetCatalog.All.Select(d => d.Category).Distinct())
        {
            root.Children.Add(new TextBlock { Text = cat, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0) });
            var grid = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 200, ItemHeight = 180, MaximumRowsOrColumns = 0 };
            foreach (var def in WidgetCatalog.All.Where(d => d.Category == cat))
                grid.Children.Add(PreviewTile(def));
            root.Children.Add(grid);
        }
    }

    private static Style? Accent() => Application.Current.Resources.TryGetValue("AccentButtonStyle", out var s) ? s as Style : null;

    private FrameworkElement PreviewTile(WidgetDef def)
    {
        var previewInst = new WidgetInstance { TypeId = def.TypeId };
        FrameworkElement preview;
        try { preview = def.Build(previewInst, false); } catch { preview = new TextBlock { Text = def.Name }; }

        var previewBox = new Border
        {
            Height = 96, CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.FromArgb(255, 36, 36, 42)),
            Child = preview, Padding = new Thickness(6), Margin = new Thickness(0, 0, 0, 6)
        };
        var name = new TextBlock { Text = def.Name, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
        var add = new Button { Content = "הוסף לשולחן", HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12 };
        add.Click += (_, _) => AddWidget(def);

        var card = new StackPanel { Spacing = 2, Width = 184, Margin = new Thickness(0, 0, 10, 10) };
        card.Children.Add(previewBox); card.Children.Add(name); card.Children.Add(add);
        return new Border { Style = CardStyle(), Child = card, Padding = new Thickness(8), Margin = new Thickness(0, 0, 8, 8) };
    }

    private static Style? CardStyle() => null;

    private void AddWidget(WidgetDef def)
    {
        var inst = new WidgetInstance { TypeId = def.TypeId, Title = def.Name, Width = def.W, Height = def.H, X = 240, Y = 240 };
        WidgetService.Instance.Add(inst);
        WidgetController.Open(inst);
        RenderActive();
    }

    private async System.Threading.Tasks.Task CreateCustom()
    {
        var typeCombo = new ComboBox { Header = "בסיס הווידג'ט", MinWidth = 220 };
        var bases = new (string id, string name)[] { ("label", "תווית טקסט"), ("clock_digital", "שעון"), ("counter", "מונה"), ("sticky_note", "פתק"), ("quick_launch", "הפעלה מהירה"), ("image_frame", "תמונה"), ("progress_ring", "טבעת התקדמות"), ("countdown", "ספירה לאחור"), ("search_web", "חיפוש רשת") };
        foreach (var b in bases) typeCombo.Items.Add(b.name);
        typeCombo.SelectedIndex = 0;
        var titleBox = new TextBox { Header = "כותרת", Text = "הווידג'ט שלי" };
        var accentBox = new TextBox { Header = "צבע הדגשה (HEX)", Text = "#0078D7", Width = 160 };
        var panel = new StackPanel { Spacing = 10, Children = { typeCombo, titleBox, accentBox } };
        var dlg = new ContentDialog { Title = "ווידג'ט מותאם אישית", Content = panel, PrimaryButtonText = "צור", CloseButtonText = "ביטול", XamlRoot = XamlRoot };
        if (await dlg.ShowAsync() == ContentDialogResult.Primary)
        {
            var baseId = bases[typeCombo.SelectedIndex].id;
            var def = WidgetCatalog.ById(baseId);
            var inst = new WidgetInstance { TypeId = baseId, Title = titleBox.Text, Accent = accentBox.Text.Trim(), Width = def?.W ?? 220, Height = def?.H ?? 140, X = 260, Y = 260 };
            WidgetService.Instance.Add(inst);
            WidgetController.Open(inst);
            RenderActive();
        }
    }

    private void RenderActive()
    {
        _active.Children.Clear();
        var list = WidgetService.Instance.Instances;
        if (list.Count == 0) { _active.Children.Add(new TextBlock { Text = "אין ווידג'טים פעילים.", Opacity = 0.6 }); return; }
        foreach (var inst in list.ToList())
        {
            var def = WidgetCatalog.ById(inst.TypeId);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new TextBlock { Text = (string.IsNullOrWhiteSpace(inst.Title) ? def?.Name : inst.Title) + $"  ({def?.Name})", VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 0);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var show = new Button { Content = WidgetService.Instance.IsOpen(inst.InstanceId) ? "הצג" : "פתח" };
            show.Click += (_, _) => WidgetController.Open(inst);
            var rem = new Button { Content = "הסר" };
            rem.Click += (_, _) => { WidgetController.Close(inst.InstanceId); WidgetService.Instance.Remove(inst.InstanceId); RenderActive(); };
            btns.Children.Add(show); btns.Children.Add(rem);
            Grid.SetColumn(btns, 1);
            g.Children.Add(t); g.Children.Add(btns);
            _active.Children.Add(g);
        }
    }
}
