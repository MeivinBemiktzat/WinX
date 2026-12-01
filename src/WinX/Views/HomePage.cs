using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using WinX.Helpers;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

public sealed class HomePage : Page
{
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Build();
    }

    private void Build()
    {
        var root = new StackPanel { Spacing = 18, Margin = new Thickness(28, 20, 28, 28) };

        root.Children.Add(new TextBlock { Text = "WinX", FontSize = 40, FontWeight = Microsoft.UI.Text.FontWeights.Bold });
        root.Children.Add(new TextBlock
        {
            Text = "מרכז כלים מתקדם ל-Windows — התאמה אישית, שליטה ויכולות חדשות למערכת.",
            Opacity = 0.75, FontSize = 15, TextWrapping = TextWrapping.Wrap
        });

        var fav = SettingsService.Instance.Settings.Favorites
            .Select(id => ToolRegistry.Instance.ById(id)).Where(t => t != null).Cast<ToolInfo>().ToList();
        if (fav.Count > 0)
        {
            root.Children.Add(Section("מועדפים", ""));
            root.Children.Add(TileGrid(fav));
        }

        var recent = SettingsService.Instance.Settings.RecentTools
            .Select(id => ToolRegistry.Instance.ById(id)).Where(t => t != null).Cast<ToolInfo>().Take(6).ToList();
        if (recent.Count > 0)
        {
            root.Children.Add(Section("נפתחו לאחרונה", ""));
            root.Children.Add(TileGrid(recent));
        }

        foreach (var cat in ToolRegistry.Instance.Categories)
        {
            var tools = ToolRegistry.Instance.InCategory(cat)
                .Where(t => SettingsService.Instance.IsModuleEnabled(t.Id)).ToList();
            if (tools.Count == 0) continue;
            root.Children.Add(Section(cat, tools.First().Glyph));
            root.Children.Add(TileGrid(tools));
        }

        Content = Ui.Scroll(root);
    }

    private static TextBlock Section(string title, string glyph) => new()
    {
        Text = title,
        FontSize = 19,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Margin = new Thickness(0, 10, 0, 0)
    };

    private UIElement TileGrid(System.Collections.Generic.List<ToolInfo> tools)
    {
        var wrap = new VariableSizedWrapGrid
        {
            Orientation = Orientation.Horizontal,
            ItemWidth = 230,
            ItemHeight = 96,
            MaximumRowsOrColumns = 0
        };
        foreach (var t in tools)
            wrap.Children.Add(Tile(t));
        return wrap;
    }

    private Button Tile(ToolInfo t)
    {
        var icon = new FontIcon { Glyph = t.Glyph, FontSize = 24 };
        var title = new TextBlock { Text = t.Title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        var desc = new TextBlock { Text = t.Description, Opacity = 0.7, FontSize = 11, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(icon, 0);
        icon.Margin = new Thickness(0, 0, 12, 0);
        icon.VerticalAlignment = VerticalAlignment.Top;
        var texts = new StackPanel { Spacing = 2 };
        texts.Children.Add(title);
        texts.Children.Add(desc);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(icon);
        grid.Children.Add(texts);

        var btn = new Button
        {
            Content = grid,
            Margin = new Thickness(0, 0, 10, 10),
            Padding = new Thickness(14),
            Width = 220,
            Height = 86,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(8)
        };
        btn.Click += (_, _) =>
        {
            if (App.MainWindow is MainWindow mw) mw.NavigateToTool(t.Id);
        };
        return btn;
    }
}
