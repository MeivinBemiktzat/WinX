using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Helpers;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

/// <summary>
/// בסיס לכל עמודי הכלים. בונה כותרת אחידה ומספק גישה למטא-דאטה של הכלי.
/// התוכן נבנה באירוע Loaded (ולא בתוך קריאת ה-Navigate) כדי להימנע
/// מבעיות אתחול בשכבת ה-WinRT. העמודים נבנים בקוד (ללא XAML) לאחידות.
/// </summary>
public abstract class ToolPage : Page
{
    protected ToolInfo? Tool { get; private set; }
    protected StackPanel Root { get; private set; } = new();

    private bool _built;

    protected abstract string ToolId { get; }

    protected ToolPage()
    {
        this.Loaded += OnPageLoaded;
        this.Unloaded += (_, _) => { try { OnCleanup(); } catch { } };
    }

    /// <summary>משוחרר כשעוזבים את העמוד — לעצירת טיימרים ומשאבים.</summary>
    protected virtual void OnCleanup() { }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        if (_built) return;
        _built = true;

        Tool = ToolRegistry.Instance.ById(ToolId);
        Root = Ui.PageRoot(Tool?.Title ?? "כלי", Tool?.Description ?? "", Tool?.Glyph ?? "");

        if (Tool is { RequiresElevation: true } && !ElevationHelper.IsElevated)
        {
            Root.Children.Add(Ui.Info("ייתכן שיידרשו הרשאות מנהל",
                "חלק מהפעולות בכלי זה דורשות הפעלת WinX כמנהל כדי לפעול.",
                InfoBarSeverity.Warning));
        }

        try { BuildContent(Root); }
        catch (System.Exception ex)
        {
            Root.Children.Add(Ui.Info("שגיאה בטעינת הכלי", ex.Message, InfoBarSeverity.Error));
        }
        Content = Ui.Scroll(Root);
    }

    /// <summary>כל עמוד ממלא כאן את תוכנו תחת הכותרת.</summary>
    protected abstract void BuildContent(StackPanel root);
}
