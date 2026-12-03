using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

/// <summary>Dock צף, חסר מסגרת, בשכבת שולחן העבודה — עיצוב זכוכיתי מודרני.</summary>
public sealed class DockWindow : Window
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);

    private readonly DockConfig _cfg = DockService.Instance.Config;
    private bool _vertical;

    public DockWindow()
    {
        Title = "WinX Dock";
        _vertical = _cfg.Position is "left" or "right";
        BuildUi();
        ConfigurePresenter();
        Reposition();
    }

    private Color Accent() { try { var h = _cfg.Accent.TrimStart('#'); return Color.FromArgb(255, Convert.ToByte(h[..2], 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16)); } catch { return Color.FromArgb(255, 76, 141, 255); } }

    private void BuildUi()
    {
        var strip = new StackPanel
        {
            Orientation = _vertical ? Orientation.Vertical : Orientation.Horizontal,
            Spacing = 4,
            Padding = new Thickness(10),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.RightToLeft
        };

        foreach (var item in _cfg.Items)
            strip.Children.Add(DockItem(item));

        if (_cfg.ShowLauncher)
        {
            if (_cfg.Items.Count > 0) strip.Children.Add(Separator());
            strip.Children.Add(LauncherButton());
        }

        if (_cfg.Items.Count == 0 && !_cfg.ShowLauncher)
            strip.Children.Add(new TextBlock { Text = "הוסף תוכנות ל-Dock", Foreground = new SolidColorBrush(Colors.White), Opacity = 0.8, Margin = new Thickness(10), VerticalAlignment = VerticalAlignment.Center });

        byte a = (byte)(Math.Clamp(_cfg.Opacity, 20, 100) / 100.0 * 235);
        var glass = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(a, 26, 26, 32)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(_vertical ? 24 : (_cfg.IconSize + 26) / 2.0),
            Child = strip,
            Margin = new Thickness(12),
            Shadow = new ThemeShadow(),
            Translation = new Vector3(0, 0, 40)
        };
        // קו אור עליון עדין
        var highlight = new Border { CornerRadius = glass.CornerRadius, BorderThickness = new Thickness(0), Background = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1), GradientStops = { new GradientStop { Color = Color.FromArgb(40, 255, 255, 255), Offset = 0 }, new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 0.5 } } }, Margin = new Thickness(12), IsHitTestVisible = false };

        var root = new Grid { Background = new SolidColorBrush(Colors.Transparent), FlowDirection = FlowDirection.RightToLeft };
        root.Children.Add(glass);
        root.Children.Add(highlight);
        try { SystemBackdrop = new DesktopAcrylicBackdrop(); } catch { }
        Content = root;
    }

    private FrameworkElement DockItem(string path)
    {
        int size = _cfg.IconSize;
        var image = BuildIcon(path, size);

        var dot = new Ellipse { Width = 5, Height = 5, Fill = new SolidColorBrush(Accent()), Opacity = IsRunning(path) ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };

        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var iconHost = new Grid { Width = size, Height = size };
        iconHost.Children.Add(image);
        stack.Children.Add(iconHost);
        stack.Children.Add(dot);

        var btn = new Button
        {
            Content = stack,
            Width = size + 20,
            Height = size + 24,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(16),
            RenderTransformOrigin = new Point(0.5, _vertical ? 0.5 : 1.0)
        };
        ToolTipService.SetToolTip(btn, System.IO.Path.GetFileNameWithoutExtension(path));

        var scale = new ScaleTransform();
        var lift = new TranslateTransform();
        btn.RenderTransform = new TransformGroup { Children = { scale, lift } };
        btn.PointerEntered += (_, _) =>
        {
            if (!_cfg.Magnify) { btn.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)); return; }
            scale.ScaleX = scale.ScaleY = 1.35;
            lift.Y = _vertical ? 0 : -10;
            btn.Background = new SolidColorBrush(Color.FromArgb(36, 255, 255, 255));
        };
        btn.PointerExited += (_, _) => { scale.ScaleX = scale.ScaleY = 1; lift.Y = 0; btn.Background = new SolidColorBrush(Colors.Transparent); };
        btn.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception ex) { Log.Error("Dock", ex); } };
        return btn;
    }

    private FrameworkElement BuildIcon(string path, int size)
    {
        var png = IconUtil.GetAppIconPng(path);
        if (png != null)
        {
            try { return new Image { Source = new BitmapImage(new Uri(png)), Width = size, Height = size }; }
            catch { }
        }
        return new FontIcon { Glyph = "", FontSize = size * 0.6, Foreground = new SolidColorBrush(Colors.White) };
    }

    private FrameworkElement LauncherButton()
    {
        int size = _cfg.IconSize;
        FrameworkElement icon;
        try { icon = new Image { Source = new BitmapImage(new Uri("ms-appx:///Assets/WinX.png")), Width = size, Height = size }; }
        catch { icon = new FontIcon { Glyph = "", FontSize = size * 0.6, Foreground = new SolidColorBrush(Colors.White) }; }
        var btn = new Button { Content = icon, Width = size + 20, Height = size + 24, Padding = new Thickness(0), Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(16), RenderTransformOrigin = new Point(0.5, _vertical ? 0.5 : 1.0) };
        ToolTipService.SetToolTip(btn, "פתח את WinX");
        var scale = new ScaleTransform(); var lift = new TranslateTransform();
        btn.RenderTransform = new TransformGroup { Children = { scale, lift } };
        btn.PointerEntered += (_, _) => { if (_cfg.Magnify) { scale.ScaleX = scale.ScaleY = 1.35; lift.Y = _vertical ? 0 : -10; } };
        btn.PointerExited += (_, _) => { scale.ScaleX = scale.ScaleY = 1; lift.Y = 0; };
        btn.Click += (_, _) => { try { if (App.MainWindow is MainWindow mw) { mw.AppWindow.Show(); mw.Activate(); } } catch { } };
        return btn;
    }

    private FrameworkElement Separator()
        => new Border { Width = _vertical ? 28 : 1, Height = _vertical ? 1 : 28, Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center };

    private static bool IsRunning(string path)
    {
        try { var name = System.IO.Path.GetFileNameWithoutExtension(path); return Process.GetProcessesByName(name).Length > 0; }
        catch { return false; }
    }

    private void ConfigurePresenter()
    {
        try
        {
            if (AppWindow.Presenter is OverlappedPresenter p)
            {
                p.SetBorderAndTitleBar(false, false);
                p.IsAlwaysOnTop = true; // ה-Dock נשאר נגיש; הווידג'טים הם ששוכבים בשכבת השולחן
                p.IsResizable = false; p.IsMaximizable = false; p.IsMinimizable = false;
            }
            AppWindow.IsShownInSwitchers = false;
        }
        catch (Exception ex) { Log.Error("Dock", ex); }
    }

    private void Reposition()
    {
        try
        {
            int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
            int visible = _cfg.Items.Count + (_cfg.ShowLauncher ? 1 : 0);
            int count = Math.Max(1, visible);
            int itemPx = _cfg.IconSize + 24;
            int thickness = _cfg.IconSize + 60;
            int length = Math.Min((_vertical ? sh : sw) - 120, count * itemPx + 60);

            int w = _vertical ? thickness : length;
            int h = _vertical ? length : thickness;
            int x = _cfg.Position switch { "left" => 8, "right" => sw - w - 8, _ => (sw - w) / 2 };
            int y = _cfg.Position switch { "top" => 8, "bottom" => sh - h - 52, "left" or "right" => (sh - h) / 2, _ => sh - h - 52 };

            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, w, h));
        }
        catch (Exception ex) { Log.Error("Dock", ex); }
    }
}
