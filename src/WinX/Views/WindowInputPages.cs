using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Helpers;

namespace WinX.Views;

// ==================== מנהל חלונות ====================
public sealed class WindowManagerPage : ToolPage
{
    protected override string ToolId => "windows";
    private readonly ComboBox _windows = new() { MinWidth = 360 };
    private List<Native.WindowEntry> _entries = new();

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("שליטה בחלונות",
            "בחר חלון פתוח ושלוט בשקיפותו, הצמדתו מעל הכול, מיקומו וגודלו. השינויים הפיכים.",
            InfoBarSeverity.Informational));

        var refresh = new Button { Content = "רענן רשימה" };
        refresh.Click += (_, _) => LoadWindows();
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _windows, refresh } });

        // שקיפות
        var opacity = new Slider { Minimum = 20, Maximum = 100, Value = 100, Width = 300, Header = "שקיפות (%)" };
        opacity.ValueChanged += (_, e) => WithSelected(h => Native.SetWindowOpacity(h, (byte)(e.NewValue / 100.0 * 255)));
        root.Children.Add(Ui.Card(opacity, "שקיפות חלון"));

        // הצמדה מעל הכול
        var topmost = new ToggleSwitch { OnContent = "מעל כל החלונות", OffContent = "רגיל" };
        topmost.Toggled += (_, _) => WithSelected(h => Native.SetTopmost(h, topmost.IsOn));
        root.Children.Add(Ui.Card(topmost, "הצמדה מעל חלונות אחרים"));

        // תבניות הצמדה
        var snap = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        snap.Children.Add(SnapBtn("חצי שמאל", 0));
        snap.Children.Add(SnapBtn("חצי ימין", 1));
        snap.Children.Add(SnapBtn("חצי עליון", 2));
        snap.Children.Add(SnapBtn("חצי תחתון", 3));
        snap.Children.Add(SnapBtn("מרכז", 4));
        snap.Children.Add(SnapBtn("מסך מלא", 5));
        root.Children.Add(Ui.Card(snap, "תבניות חלוקת מסך (Snap)"));

        LoadWindows();
    }

    private Button SnapBtn(string label, int mode)
    {
        var b = new Button { Content = label };
        b.Click += (_, _) => WithSelected(h => Snap(h, mode));
        return b;
    }

    private void LoadWindows()
    {
        _entries = Native.EnumerateTopLevelWindows()
            .Where(w => w.Handle != WinRtHandle())
            .OrderBy(w => w.Title).ToList();
        _windows.ItemsSource = _entries.Select(e => e.Title).ToList();
        if (_entries.Count > 0) _windows.SelectedIndex = 0;
    }

    private IntPtr WinRtHandle()
    {
        try { return WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow); }
        catch { return IntPtr.Zero; }
    }

    private void WithSelected(Action<IntPtr> action)
    {
        int i = _windows.SelectedIndex;
        if (i < 0 || i >= _entries.Count) return;
        try { action(_entries[i].Handle); } catch { }
    }

    private void Snap(IntPtr h, int mode)
    {
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
        int x = 0, y = 0, w = sw, ht = sh;
        switch (mode)
        {
            case 0: w = sw / 2; break;
            case 1: x = sw / 2; w = sw / 2; break;
            case 2: ht = sh / 2; break;
            case 3: y = sh / 2; ht = sh / 2; break;
            case 4: w = (int)(sw * 0.6); ht = (int)(sh * 0.6); x = (sw - w) / 2; y = (sh - ht) / 2; break;
            case 5: break;
        }
        Native.SetWindowPos(h, IntPtr.Zero, x, y, w, ht, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int i);
}

// ==================== הצגת מקשים ולחיצות ====================
public sealed class KeystrokePage : ToolPage
{
    protected override string ToolId => "keystroke";
    private DispatcherTimer? _timer;
    private readonly TextBlock _keys = new() { FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.Bold, MinHeight = 60, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _mouse = new() { FontSize = 16, Opacity = 0.8 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("הצגת קלט חי",
            "המקשים והלחצנים הנלחצים כעת מוצגים כאן — שימושי להדרכות, סרטונים והקלטות מסך.",
            InfoBarSeverity.Informational));
        root.Children.Add(Ui.Card(_keys, "מקשים נלחצים"));
        root.Children.Add(Ui.Card(_mouse, "עכבר"));

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _timer.Tick += (_, _) => Poll();
        _timer.Start();
    }

    private void Poll()
    {
        var parts = new List<string>();
        void Chk(int vk, string name) { if ((Native.GetAsyncKeyState(vk) & 0x8000) != 0) parts.Add(name); }

        Chk(0x11, "Ctrl"); Chk(0x12, "Alt"); Chk(0x10, "Shift"); Chk(0x5B, "Win");
        for (int vk = 0x30; vk <= 0x5A; vk++) // 0-9, A-Z
            if ((Native.GetAsyncKeyState(vk) & 0x8000) != 0) parts.Add(((char)vk).ToString());
        for (int vk = 0x70; vk <= 0x7B; vk++) // F1-F12
            Chk(vk, "F" + (vk - 0x6F));
        Chk(0x0D, "Enter"); Chk(0x08, "Back"); Chk(0x20, "Space"); Chk(0x1B, "Esc"); Chk(0x09, "Tab");
        Chk(0x25, "←"); Chk(0x26, "↑"); Chk(0x27, "→"); Chk(0x28, "↓");

        _keys.Text = parts.Count > 0 ? string.Join(" + ", parts) : "—";

        var m = new List<string>();
        if ((Native.GetAsyncKeyState(0x01) & 0x8000) != 0) m.Add("לחצן שמאלי");
        if ((Native.GetAsyncKeyState(0x02) & 0x8000) != 0) m.Add("לחצן ימני");
        if ((Native.GetAsyncKeyState(0x04) & 0x8000) != 0) m.Add("לחצן אמצעי");
        Native.GetCursorPos(out var p);
        _mouse.Text = (m.Count > 0 ? string.Join(", ", m) + " · " : "") + $"מיקום {p.X}, {p.Y}";
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    { base.OnNavigatedFrom(e); _timer?.Stop(); }
}
