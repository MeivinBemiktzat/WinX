using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

// ===================== חלונית צד צפה =====================
public sealed class FeedSidePanelWindow : Window
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);
    private readonly StackPanel _list = new() { Spacing = 8 };

    public FeedSidePanelWindow()
    {
        Title = "WinX Live Feed";
        BuildUi();
        Configure();
        FeedService.Instance.Updated += OnUpdated;
        Closed += (_, _) => FeedService.Instance.Updated -= OnUpdated;
        Render();
    }

    private void OnUpdated(object? s, EventArgs e) { try { DispatcherQueue?.TryEnqueue(Render); } catch { } }

    private void BuildUi()
    {
        var title = new TextBlock { Text = "עדכונים אחרונים", FontSize = 16, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var refresh = new Button { Content = new FontIcon { Glyph = "", FontSize = 13 }, Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0) };
        refresh.Click += async (_, _) => await FeedService.Instance.RefreshAllAsync();
        var close = new Button { Content = new FontIcon { Glyph = "", FontSize = 13 }, Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0) };
        close.Click += (_, _) => { FeedService.Instance.Settings.SidePanelEnabled = false; FeedService.Instance.SaveSettings(); this.Close(); };

        var header = new Grid { Padding = new Thickness(14, 10, 14, 10) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(title, 0);
        var hb = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 }; hb.Children.Add(refresh); hb.Children.Add(close);
        Grid.SetColumn(hb, 1);
        header.Children.Add(title); header.Children.Add(hb);

        var scroll = new ScrollViewer { Content = _list, Padding = new Thickness(12, 0, 12, 12), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var root = new Grid { FlowDirection = FlowDirection.RightToLeft };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0); Grid.SetRow(scroll, 1);
        root.Children.Add(header); root.Children.Add(scroll);
        try { SystemBackdrop = new DesktopAcrylicBackdrop(); } catch { }
        Content = root;
    }

    private void Configure()
    {
        try
        {
            if (AppWindow.Presenter is OverlappedPresenter p)
            { p.SetBorderAndTitleBar(false, false); p.IsAlwaysOnTop = true; p.IsResizable = false; p.IsMaximizable = false; p.IsMinimizable = false; }
            AppWindow.IsShownInSwitchers = false;
            int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
            int w = 360, h = sh - 80;
            int x = FeedService.Instance.Settings.SidePanelEdge == "left" ? 0 : sw - w;
            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, 20, w, h));
        }
        catch (Exception ex) { Log.Error("Feed", ex); }
    }

    private void Render()
    {
        _list.Children.Clear();
        var set = FeedService.Instance.Settings;
        System.Collections.Generic.IEnumerable<FeedItem> items;
        if (!string.IsNullOrEmpty(set.SidePanelChannelId) && FeedService.Instance.Channels.FirstOrDefault(c => c.Id == set.SidePanelChannelId) is FeedChannel ch)
            items = FeedService.Instance.ForChannel(ch);
        else items = FeedService.Instance.Query();
        foreach (var it in items.Take(40)) _list.Children.Add(Row(it));
        if (!_list.Children.Any()) _list.Children.Add(new TextBlock { Text = "אין עדכונים.", Opacity = 0.6 });
    }

    private UIElement Row(FeedItem it)
    {
        var sp = new StackPanel { Spacing = 2, Padding = new Thickness(10) };
        sp.Children.Add(new TextBlock { Text = it.Title, FontWeight = it.IsRead ? FontWeights.Normal : FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis });
        sp.Children.Add(new TextBlock { Text = $"{it.SourceName} · {FeedReaderPage.Ago(it.Published)}", Opacity = 0.6, FontSize = 11 });
        var btn = new Button { Content = sp, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Right, Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)), BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(8) };
        btn.Click += (_, _) => { FeedService.Instance.MarkRead(it); try { Process.Start(new ProcessStartInfo(it.Link) { UseShellExecute = true }); } catch { } };
        return btn;
    }
}

public static class FeedSidePanel
{
    private static FeedSidePanelWindow? _win;
    public static void Open() { Close(); try { _win = new FeedSidePanelWindow(); _win.Activate(); } catch (Exception ex) { Log.Error("Feed", ex); } }
    public static void Close() { try { _win?.Close(); } catch { } _win = null; }
    public static void RestoreOnStartup() { if (FeedService.Instance.Settings.SidePanelEnabled) Open(); }
}

// ===================== התראות =====================
public static class FeedToast
{
    private static bool _init;

    public static void Init()
    {
        if (_init) return;
        try { Microsoft.Windows.AppNotifications.AppNotificationManager.Default.Register(); _init = true; }
        catch (Exception ex) { Log.Error("Toast", ex); }
    }

    public static void HookFeed()
    {
        FeedService.Instance.NewItemsArrived -= OnNew;
        FeedService.Instance.NewItemsArrived += OnNew;
    }

    private static void OnNew(object? s, System.Collections.Generic.List<FeedItem> items)
    {
        var set = FeedService.Instance.Settings;
        if (!set.NotificationsEnabled) return;
        Init();
        int shown = 0;
        foreach (var it in items)
        {
            bool match = set.NotifyAllNew
                || (set.NotifyKeywords.Count > 0 && set.NotifyKeywords.Any(k => k.Length > 0 && it.Title.Contains(k, StringComparison.OrdinalIgnoreCase)))
                || (set.NotifySourceIds.Contains(it.SourceId));
            if (!match) continue;
            Show(it.SourceName, it.Title, it.Link);
            if (++shown >= 3) break; // לא להציף
        }
    }

    public static void Show(string title, string body, string? launchUrl = null)
    {
        try
        {
            Init();
            var b = new Microsoft.Windows.AppNotifications.Builder.AppNotificationBuilder()
                .AddText(title)
                .AddText(body);
            if (!string.IsNullOrEmpty(launchUrl)) b.SetAppLogoOverride(new Uri("ms-appx:///Assets/WinX.png"));
            Microsoft.Windows.AppNotifications.AppNotificationManager.Default.Show(b.BuildNotification());
        }
        catch (Exception ex) { Log.Error("Toast", ex); }
    }
}
