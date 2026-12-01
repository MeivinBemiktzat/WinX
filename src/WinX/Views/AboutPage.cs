using System;
using System.Diagnostics;
using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

public sealed class AboutPage : Page
{
    public AboutPage()
    {
        this.Loaded += (_, _) => Build();
    }

    private void Build()
    {
        var root = Ui.PageRoot("אודות WinX", "מרכז כלים מתקדם ל-Windows.", "");

        var ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0.0";
        var sp = new StackPanel { Spacing = 6 };
        sp.Children.Add(new TextBlock { Text = $"גרסה {ver}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        sp.Children.Add(new TextBlock { Text = "עבודה מקומית ואופליין, ללא תלות בשירותי ענן.", Opacity = 0.8, TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = $"מספר כלים פעילים: {ToolRegistry.Instance.Tools.Count}", Opacity = 0.8 });
        sp.Children.Add(new TextBlock { Text = $"מערכת: {Environment.OSVersion.VersionString}", Opacity = 0.8 });
        root.Children.Add(Ui.Card(sp, "מידע"));

        var checkBtn = new Button { Content = "בדוק עדכונים" };
        var upd = new TextBlock { Opacity = 0.75 };
        checkBtn.Click += async (_, _) =>
        {
            upd.Text = "בודק...";
            var res = await UpdateService.CheckAsync();
            upd.Text = res;
        };
        var repoBtn = new Button { Content = "פתח דף הפרויקט ב-GitHub" };
        repoBtn.Click += (_, _) => Process.Start(new ProcessStartInfo
        { FileName = "https://github.com/MeivinBemiktzat/WinX", UseShellExecute = true });

        var up = new StackPanel { Spacing = 10 };
        up.Children.Add(checkBtn); up.Children.Add(upd); up.Children.Add(repoBtn);
        root.Children.Add(Ui.Card(up, "עדכונים ופרויקט"));

        Content = Ui.Scroll(root);
    }
}
