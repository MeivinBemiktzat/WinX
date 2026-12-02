using System;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

// ==================== כוונונים ונוחות ====================
public sealed class TweaksPage : ToolPage
{
    protected override string ToolId => "tweaks";
    private const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("כוונונים ונוחות",
            "כוונונים אמיתיים לשיפור המראה והנוחות שאינם זמינים בקלות בהגדרות Windows. כולם נכתבים לרישום המשתמש וניתנים לביטול. חלקם דורשים הפעלה מחדש של סייר הקבצים.",
            InfoBarSeverity.Informational));

        root.Children.Add(Group("סייר קבצים",
            Dword("הצג קבצים וסיומות מוסתרים", Adv, "Hidden", 1, 2),
            Dword("הצג סיומות קבצים", Adv, "HideFileExt", 0, 1),
            Dword("פתח ל\"המחשב הזה\" במקום גישה מהירה", Adv, "LaunchTo", 1, 2),
            Dword("הרחב לתיקייה הנוכחית בעץ הניווט", Adv, "NavPaneExpandToCurrentFolder", 1, 0),
            Dword("הצג נתיב מלא בשורת הכותרת", @"Software\Microsoft\Windows\CurrentVersion\Explorer\CabinetState", "FullPath", 1, 0)));

        root.Children.Add(Group("תפריט לחיצה ימנית",
            ClassicContextMenuToggle()));

        root.Children.Add(Group("אפקטים ומראה",
            Dword("אפקטי שקיפות במערכת", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1, 0),
            Dword("צבע הדגשה בשורות כותרת ובגבולות", @"Software\Microsoft\Windows\DWM", "ColorPrevalence", 1, 0),
            StringTweak("אנימציות חלונות", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "1", "0")));

        const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        root.Children.Add(Group("מראה כללי וחלונות",
            Dword("מצב כהה לאפליקציות", Personalize, "AppsUseLightTheme", 0, 1),
            Dword("מצב כהה למערכת (שורת משימות ותפריט התחל)", Personalize, "SystemUsesLightTheme", 0, 1),
            Dword("הצעות הצמדה (Snap Assist)", Adv, "SnapAssist", 1, 0),
            StringTweak("תפריטים מהירים (ללא השהיית פתיחה)", @"Control Panel\Desktop", "MenuShowDelay", "0", "400")));

        root.Children.Add(Group("שורת המשימות (מתקדם)",
            Dword("הצג \"סיום משימה\" בלחיצה ימנית (Win11)", Adv, "TaskbarEndTask", 1, 0),
            GlomCombo()));

        root.Children.Add(Group("עכבר ומקלדת",
            Dword("הצג מסגרת בחירה שקופה חלקה", Adv, "ListviewAlphaSelect", 1, 0),
            Dword("צלליות לאייקונים בשולחן העבודה", Adv, "ListviewShadow", 1, 0)));

        var restart = new Button { Content = "החל שינויים (הפעל מחדש את סייר הקבצים)", Style = Accent() };
        restart.Click += (_, _) => { ExperienceService.RestartExplorer(); };
        root.Children.Add(restart);
    }

    private static Style? Accent() => Application.Current.Resources.TryGetValue("AccentButtonStyle", out var s) ? s as Style : null;

    private Border Group(string title, params UIElement[] items)
    {
        var sp = new StackPanel { Spacing = 10 };
        foreach (var i in items) sp.Children.Add(i);
        return Ui.Card(sp, title);
    }

    private ToggleSwitch Dword(string label, string path, string name, int onVal, int offVal)
    {
        int cur = Read(path, name, offVal);
        var ts = new ToggleSwitch { Header = label, IsOn = cur == onVal };
        ts.Toggled += (_, _) =>
        {
            Write(path, name, ts.IsOn ? onVal : offVal);
            Log.Action("Tweaks", $"{name}={(ts.IsOn ? onVal : offVal)}");
        };
        return ts;
    }

    private ToggleSwitch StringTweak(string label, string path, string name, string onVal, string offVal)
    {
        string cur = ReadStr(path, name, offVal);
        var ts = new ToggleSwitch { Header = label, IsOn = cur == onVal };
        ts.Toggled += (_, _) =>
        {
            try { using var k = Registry.CurrentUser.CreateSubKey(path); k?.SetValue(name, ts.IsOn ? onVal : offVal, RegistryValueKind.String); } catch { }
        };
        return ts;
    }

    private ComboBox GlomCombo()
    {
        var combo = new ComboBox { Header = "קיבוץ לחצני שורת המשימות", MinWidth = 240 };
        combo.Items.Add("תמיד"); combo.Items.Add("כשהשורה מלאה"); combo.Items.Add("לעולם לא");
        combo.SelectedIndex = Read(Adv, "TaskbarGlomLevel", 0);
        combo.SelectionChanged += (_, _) => Write(Adv, "TaskbarGlomLevel", combo.SelectedIndex);
        return combo;
    }

    private ToggleSwitch ClassicContextMenuToggle()
    {
        const string clsid = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32";
        bool classic;
        try { using var k = Registry.CurrentUser.OpenSubKey(clsid); classic = k != null; } catch { classic = false; }
        var ts = new ToggleSwitch { Header = "תפריט לחיצה ימנית קלאסי (כמו Windows 10)", IsOn = classic };
        ts.Toggled += (_, _) =>
        {
            try
            {
                if (ts.IsOn)
                {
                    using var k = Registry.CurrentUser.CreateSubKey(clsid);
                    k?.SetValue("", "", RegistryValueKind.String);
                }
                else
                {
                    Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", false);
                }
                Log.Action("Tweaks", $"classic context menu = {ts.IsOn}");
            }
            catch (Exception ex) { Log.Error("Tweaks", ex); }
        };
        return ts;
    }

    private static int Read(string path, string name, int def)
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(path); return k?.GetValue(name) is int v ? v : def; }
        catch { return def; }
    }
    private static string ReadStr(string path, string name, string def)
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(path); return k?.GetValue(name)?.ToString() ?? def; }
        catch { return def; }
    }
    private static void Write(string path, string name, int val)
    {
        try { using var k = Registry.CurrentUser.CreateSubKey(path); k?.SetValue(name, val, RegistryValueKind.DWord); }
        catch (Exception ex) { Log.Error("Tweaks", ex); }
    }
}

// ==================== היסטוריית פעולות (Log) ====================
public sealed class ActivityLogPage : ToolPage
{
    protected override string ToolId => "activitylog";
    private readonly StackPanel _list = new() { Spacing = 2 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("היסטוריית פעולות",
            "כל פעולה, שינוי ושגיאה נרשמים כאן ולקובץ לוג מקומי. שימושי למעקב ולאיתור תקלות.",
            InfoBarSeverity.Informational));
        var refresh = new Button { Content = "רענן" };
        refresh.Click += (_, _) => Render();
        var open = new Button { Content = "פתח קובץ לוג" };
        open.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(Log.LogFile) { UseShellExecute = true }); } catch { } };
        var clear = new Button { Content = "נקה" };
        clear.Click += (_, _) => { Log.Clear(); Render(); };
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { refresh, open, clear } });
        root.Children.Add(Ui.Card(_list, "פעולות אחרונות"));
        Render();
    }

    private void Render()
    {
        _list.Children.Clear();
        foreach (var e in Log.Recent())
        {
            var color = e.Level switch
            {
                Log.Level.Error => "#E74C3C",
                Log.Level.Warn => "#E67E22",
                Log.Level.Action => "#2E86DE",
                _ => null
            };
            var tb = new TextBlock
            {
                Text = $"[{e.Time:HH:mm:ss}] {e.Source}: {e.Message}",
                FontSize = 12, TextWrapping = TextWrapping.Wrap
            };
            if (color != null)
                tb.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(ColorFromHex(color));
            _list.Children.Add(tb);
        }
        if (_list.Children.Count == 0) _list.Children.Add(new TextBlock { Text = "אין פעולות עדיין.", Opacity = 0.6 });
    }

    private static Windows.UI.Color ColorFromHex(string hex)
    {
        hex = hex.TrimStart('#');
        return Windows.UI.Color.FromArgb(255,
            Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16));
    }
}
