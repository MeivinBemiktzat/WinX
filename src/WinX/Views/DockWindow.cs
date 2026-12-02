using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Windowing;
using Microsoft.UI;
using Windows.UI;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

/// <summary>Dock צף, חסר מסגרת, תמיד מעל — עם אייקוני תוכנות אמיתיים.</summary>
public sealed class DockWindow : Window
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);

    public DockWindow()
    {
        Title = "WinX Dock";
        BuildUi();
        ConfigurePresenter();
        Reposition();
    }

    private void BuildUi()
    {
        var cfg = DockService.Instance.Config;
        bool vertical = cfg.Position is "left" or "right";
        var panel = new StackPanel
        {
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal,
            Spacing = 6,
            Padding = new Thickness(10),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.RightToLeft
        };

        foreach (var item in cfg.Items)
            panel.Children.Add(BuildDockButton(item, cfg.IconSize));

        if (cfg.Items.Count == 0)
            panel.Children.Add(new TextBlock
            {
                Text = "הוסף תוכנות ל-Dock",
                Foreground = new SolidColorBrush(Color.FromArgb(230, 235, 235, 240)),
                Opacity = 0.85,
                Margin = new Thickness(10),
                VerticalAlignment = VerticalAlignment.Center,
                FlowDirection = FlowDirection.RightToLeft
            });

        // רקע זכוכית: שכבת צבע חצי-שקופה עם מסגרת עדינה וצל
        var inner = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(185, 28, 28, 34)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Child = panel,
            Margin = new Thickness(10),
            Shadow = new ThemeShadow(),
            Translation = new System.Numerics.Vector3(0, 0, 32)
        };

        var root = new Grid { Background = new SolidColorBrush(Colors.Transparent) };
        root.FlowDirection = FlowDirection.RightToLeft;
        root.Children.Add(inner);
        try { SystemBackdrop = new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop(); } catch { }
        Content = root;
    }

    private Button BuildDockButton(string path, int size)
    {
        var btn = new Button
        {
            Width = size + 16,
            Height = size + 16,
            Padding = new Thickness(6),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(14)
        };
        ToolTipService.SetToolTip(btn, System.IO.Path.GetFileNameWithoutExtension(path));

        var png = IconUtil.GetAppIconPng(path);
        if (png != null)
        {
            try { btn.Content = new Image { Source = new BitmapImage(new Uri(png)), Width = size, Height = size }; }
            catch { btn.Content = new FontIcon { Glyph = "", FontSize = size * 0.6 }; }
        }
        else btn.Content = new FontIcon { Glyph = "", FontSize = size * 0.6 };

        // אנימציית ריחוף עדינה
        btn.PointerEntered += (_, _) => Scale(btn, 1.18f);
        btn.PointerExited += (_, _) => Scale(btn, 1.0f);

        btn.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Error("Dock", ex); }
        };
        return btn;
    }

    private static void Scale(FrameworkElement el, float s)
    {
        el.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        el.RenderTransform = new ScaleTransform { ScaleX = s, ScaleY = s };
    }

    private void ConfigurePresenter()
    {
        try
        {
            if (AppWindow.Presenter is OverlappedPresenter p)
            {
                p.SetBorderAndTitleBar(false, false);
                p.IsAlwaysOnTop = true;
                p.IsResizable = false;
                p.IsMaximizable = false;
                p.IsMinimizable = false;
            }
            AppWindow.IsShownInSwitchers = false;
        }
        catch (Exception ex) { Log.Error("Dock", ex); }
    }

    private void Reposition()
    {
        try
        {
            var cfg = DockService.Instance.Config;
            int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
            int count = Math.Max(1, cfg.Items.Count);
            int itemPx = cfg.IconSize + 20;
            bool vertical = cfg.Position is "left" or "right";
            int w = vertical ? (cfg.IconSize + 44) : Math.Min(sw - 80, count * itemPx + 40);
            int h = vertical ? Math.Min(sh - 120, count * itemPx + 40) : (cfg.IconSize + 44);

            int x = cfg.Position switch { "left" => 12, "right" => sw - w - 12, _ => (sw - w) / 2 };
            int y = cfg.Position switch { "top" => 12, "bottom" => sh - h - 60, "left" or "right" => (sh - h) / 2, _ => sh - h - 60 };

            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, w, h));
        }
        catch (Exception ex) { Log.Error("Dock", ex); }
    }
}
