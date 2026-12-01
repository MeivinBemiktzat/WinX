using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace WinX.Helpers;

/// <summary>
/// עזרי UI משותפים ליצירת רכיבים אחידים בכל חלקי התוכנה.
/// </summary>
internal static class Ui
{
    public static StackPanel PageRoot(string title, string subtitle, string glyph)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        header.Children.Add(new FontIcon { Glyph = glyph, FontSize = 30, VerticalAlignment = VerticalAlignment.Center });
        var texts = new StackPanel();
        texts.Children.Add(new TextBlock { Text = title, FontSize = 26, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        if (!string.IsNullOrEmpty(subtitle))
            texts.Children.Add(new TextBlock
            {
                Text = subtitle,
                Opacity = 0.75,
                TextWrapping = TextWrapping.Wrap
            });
        header.Children.Add(texts);

        var root = new StackPanel { Spacing = 16, Margin = new Thickness(24, 16, 24, 24) };
        root.Children.Add(header);
        return root;
    }

    public static Border Card(UIElement content, string? header = null)
    {
        var stack = new StackPanel { Spacing = 10 };
        if (!string.IsNullOrEmpty(header))
            stack.Children.Add(new TextBlock
            {
                Text = header,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                FontSize = 15
            });
        stack.Children.Add(content);

        return new Border
        {
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Child = stack
        };
    }

    public static InfoBar Info(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Informational)
        => new()
        {
            Title = title,
            Message = message,
            Severity = severity,
            IsOpen = true,
            IsClosable = false
        };

    public static void CopyToClipboard(string text)
    {
        var pkg = new DataPackage();
        pkg.SetText(text ?? string.Empty);
        Clipboard.SetContent(pkg);
    }

    public static ScrollViewer Scroll(UIElement content)
        => new()
        {
            Content = content,
            VerticalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
}
