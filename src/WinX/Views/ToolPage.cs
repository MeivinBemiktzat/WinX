using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinX.Helpers;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

/// <summary>
/// בסיס לכל עמודי הכלים. בונה כותרת אחידה ומספק גישה למטא-דאטה של הכלי.
/// העמודים נבנים כולם בקוד (ללא XAML) לאחידות ויציבות.
/// </summary>
public abstract class ToolPage : Page
{
    protected ToolInfo? Tool { get; private set; }
    protected StackPanel Root { get; private set; } = new();

    protected abstract string ToolId { get; }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Tool = ToolRegistry.Instance.ById(ToolId);
        Root = Ui.PageRoot(Tool?.Title ?? "כלי", Tool?.Description ?? "", Tool?.Glyph ?? "");

        if (Tool is { RequiresElevation: true } && !ElevationHelper.IsElevated)
        {
            Root.Children.Add(Ui.Info("ייתכן שיידרשו הרשאות מנהל",
                "חלק מהפעולות בכלי זה דורשות הפעלת WinX כמנהל כדי לפעול.",
                InfoBarSeverity.Warning));
        }

        BuildContent(Root);
        Content = Ui.Scroll(Root);
    }

    /// <summary>כל עמוד ממלא כאן את תוכנו תחת הכותרת.</summary>
    protected abstract void BuildContent(StackPanel root);
}
