using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WinX.Helpers;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

public sealed class FeedReaderPage : ToolPage
{
    protected override string ToolId => "livefeed";
    private readonly FeedService _svc = FeedService.Instance;
    private readonly StackPanel _list = new() { Spacing = 10 };
    private readonly TextBox _search = new() { PlaceholderText = "חיפוש בכותרות...", Width = 260 };
    private readonly ComboBox _filter = new() { MinWidth = 140 };
    private readonly ComboBox _category = new() { MinWidth = 160 };
    private readonly TextBlock _status = new() { Opacity = 0.7 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("עדכונים",
            "מרכז התוכן מהערוצים הנתמכים. נהל אותם ובחר היכן התוכן יוצג דרך \"מרכז הערוצים\" — כאן, בווידג'טים, בחלונית צד, במגש או בהתראות.",
            InfoBarSeverity.Informational));

        var refresh = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new FontIcon { Glyph = "", FontSize = 14 }, new TextBlock { Text = "רענן" } } }, Style = Accent() };
        refresh.Click += async (_, _) => { _status.Text = "מרענן..."; await _svc.RefreshAllAsync(); Render(); };
        var center = new Button { Content = "מרכז הערוצים" };
        center.Click += (_, _) => { if (App.MainWindow is MainWindow mw) mw.NavigateToTool("feedcenter"); };
        var markAll = new Button { Content = "סמן הכול כנקרא" };
        markAll.Click += (_, _) => { _svc.MarkAllRead(); Render(); };

        _filter.Items.Add("הכול"); _filter.Items.Add("שלא נקראו"); _filter.Items.Add("שמורים"); _filter.SelectedIndex = 0;
        _filter.SelectionChanged += (_, _) => Render();
        _category.Items.Add("כל הקטגוריות");
        foreach (var c in _svc.AllCategories) _category.Items.Add(c);
        _category.SelectedIndex = 0;
        _category.SelectionChanged += (_, _) => Render();
        _search.TextChanged += (_, _) => Render();

        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { refresh, center, markAll } });
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _search, _filter, _category } });
        root.Children.Add(_status);
        root.Children.Add(_list);

        _svc.Updated += OnUpdated;
        if (_svc.Sources.Count > 0) _ = FirstLoad();
        Render();
    }

    private async System.Threading.Tasks.Task FirstLoad()
    {
        _status.Text = "טוען...";
        await _svc.RefreshAllAsync();
        Render();
    }

    private void OnUpdated(object? s, EventArgs e)
    {
        try { DispatcherQueue.TryEnqueue(Render); } catch { }
    }

    protected override void OnCleanup() => _svc.Updated -= OnUpdated;

    private static Style? Accent() => Application.Current.Resources.TryGetValue("AccentButtonStyle", out var s) ? s as Style : null;

    private void Render()
    {
        _list.Children.Clear();
        bool unread = _filter.SelectedIndex == 1, saved = _filter.SelectedIndex == 2;
        string? cat = _category.SelectedIndex > 0 ? _category.SelectedItem?.ToString() : null;
        var items = _svc.Query(categories: cat != null ? new[] { cat } : null, search: _search.Text, savedOnly: saved, unreadOnly: unread).Take(80).ToList();
        _status.Text = $"{items.Count} ידיעות · {_svc.UnreadCount} שלא נקראו · {_svc.Sources.Count} מקורות";
        if (items.Count == 0)
        {
            _list.Children.Add(Ui.Card(new TextBlock { Text = _svc.Sources.Count == 0 ? "אין מקורות עדיין. פתח את \"מרכז הערוצים\" והוסף מקור." : "אין ידיעות להצגה. נסה לרענן.", Opacity = 0.7 }));
            return;
        }
        foreach (var it in items) _list.Children.Add(ItemCard(it));
    }

    private Border ItemCard(FeedItem it)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        if (!string.IsNullOrEmpty(it.ImageUrl))
        {
            try
            {
                var img = new Image { Width = 96, Height = 72, Stretch = Stretch.UniformToFill, Source = new BitmapImage(new Uri(it.ImageUrl)) };
                var b = new Border { CornerRadius = new CornerRadius(8), Child = img, Margin = new Thickness(0, 0, 12, 0), Width = 96, Height = 72 };
                Grid.SetColumn(b, 0); grid.Children.Add(b);
            }
            catch { }
        }

        var texts = new StackPanel { Spacing = 3 };
        var title = new TextBlock { Text = it.Title, FontWeight = it.IsRead ? FontWeights.Normal : FontWeights.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Opacity = it.IsRead ? 0.65 : 1 };
        var meta = new TextBlock { Text = $"{it.SourceName} · {Ago(it.Published)}", Opacity = 0.6, FontSize = 12 };
        var summary = new TextBlock { Text = it.Summary, Opacity = 0.75, FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };

        var open = new Button { Content = "פתח", Style = Accent() };
        open.Click += (_, _) => { _svc.MarkRead(it); try { Process.Start(new ProcessStartInfo(it.Link) { UseShellExecute = true }); } catch { } Render(); };
        var save = new Button { Content = new FontIcon { Glyph = it.IsSaved ? "" : "", FontSize = 14 } };
        save.Click += (_, _) => { _svc.ToggleSaved(it); Render(); };
        var read = new Button { Content = it.IsRead ? "סמן כלא נקרא" : "סמן כנקרא" };
        read.Click += (_, _) => { it.IsRead = !it.IsRead; if (it.IsRead) _svc.MarkRead(it); Render(); };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { open, save, read } };

        texts.Children.Add(title); texts.Children.Add(meta); texts.Children.Add(summary); texts.Children.Add(actions);
        Grid.SetColumn(texts, 1); grid.Children.Add(texts);
        return Ui.Card(grid);
    }

    public static string Ago(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalMinutes < 1) return "עכשיו";
        if (d.TotalMinutes < 60) return $"לפני {d.TotalMinutes:N0} דק'";
        if (d.TotalHours < 24) return $"לפני {d.TotalHours:N0} שעות";
        return t.ToString("dd/MM HH:mm");
    }
}
