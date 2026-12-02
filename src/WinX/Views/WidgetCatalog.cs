using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using WinX.Helpers;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

public sealed class WidgetDef
{
    public required string TypeId { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public int W { get; init; } = 220;
    public int H { get; init; } = 140;
    public required Func<WidgetInstance, bool, FrameworkElement> Build { get; init; }
}

internal static class WidgetUtil
{
    public static void Live(FrameworkElement el, double seconds, Action tick, bool live)
    {
        try { tick(); } catch { }
        if (!live) return;
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        t.Tick += (_, _) => { try { tick(); } catch { } };
        el.Unloaded += (_, _) => t.Stop();
        t.Start();
    }

    public static TextBlock Big(string text, double size = 34) => new()
    {
        Text = text, FontSize = size, FontWeight = FontWeights.Bold,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap
    };

    public static StackPanel Center(params UIElement[] kids)
    {
        var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 4 };
        foreach (var k in kids) sp.Children.Add(k);
        return sp;
    }

    public static Color Hex(string hex)
    {
        try { hex = hex.TrimStart('#'); return Color.FromArgb(255, Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16)); }
        catch { return Colors.DodgerBlue; }
    }

    public static FrameworkElement Metric(WidgetInstance w, string title, bool live, Func<double, string> fmt, Func<double> read, Func<double>? readPct = null)
    {
        var t = new TextBlock { Text = title, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
        var val = Big("—", 26);
        var bar = new ProgressBar { Maximum = 100, Height = 8, Foreground = new SolidColorBrush(Hex(w.Accent)) };
        var panel = Center(t, val, bar);
        System.Diagnostics.PerformanceCounter? pc = null;
        if (live) { try { pc = CreateCounter(w.TypeId); pc?.NextValue(); } catch { } }
        panel.Unloaded += (_, _) => { try { pc?.Dispose(); } catch { } };
        Live(panel, 1.5, () =>
        {
            double v = live && pc != null ? pc.NextValue() : read();
            val.Text = fmt(v);
            bar.Value = Math.Clamp(readPct?.Invoke() ?? v, 0, 100);
        }, live);
        return panel;
    }

    private static System.Diagnostics.PerformanceCounter? CreateCounter(string typeId) => typeId switch
    {
        "cpu" => new("Processor", "% Processor Time", "_Total"),
        "gpu" => System.Diagnostics.PerformanceCounterCategory.Exists("GPU Engine") ? new("GPU Engine", "Utilization Percentage", "_Total") : null,
        _ => null
    };
}

public static class WidgetCatalog
{
    public static IReadOnlyList<WidgetDef> All => _all;

    public static WidgetDef? ById(string id) => _all.FirstOrDefault(d => d.TypeId == id);

    private static readonly List<WidgetDef> _all = Build();

    private static List<WidgetDef> Build()
    {
        var list = new List<WidgetDef>();
        void Add(string id, string name, string cat, int w, int h, Func<WidgetInstance, bool, FrameworkElement> b)
            => list.Add(new WidgetDef { TypeId = id, Name = name, Category = cat, W = w, H = h, Build = b });

        // ===== זמן =====
        Add("clock_digital", "שעון דיגיטלי", "זמן", 220, 110, (w, l) => { var t = WidgetUtil.Big(""); WidgetUtil.Live(t, 1, () => t.Text = DateTime.Now.ToString("HH:mm"), l); return WidgetUtil.Center(t); });
        Add("clock_sec", "שעון עם שניות", "זמן", 240, 110, (w, l) => { var t = WidgetUtil.Big(""); WidgetUtil.Live(t, 1, () => t.Text = DateTime.Now.ToString("HH:mm:ss"), l); return WidgetUtil.Center(t); });
        Add("big_clock", "שעון ענק", "זמן", 320, 160, (w, l) => { var t = WidgetUtil.Big("", 64); WidgetUtil.Live(t, 1, () => t.Text = DateTime.Now.ToString("HH:mm"), l); return WidgetUtil.Center(t); });
        Add("clock_analog", "שעון אנלוגי", "זמן", 180, 180, (w, l) => AnalogClock(w, l));
        Add("binary_clock", "שעון בינארי", "זמן", 220, 120, (w, l) => { var t = WidgetUtil.Big("", 20); WidgetUtil.Live(t, 1, () => { var n = DateTime.Now; t.Text = $"{Convert.ToString(n.Hour, 2).PadLeft(5, '0')}\n{Convert.ToString(n.Minute, 2).PadLeft(6, '0')}\n{Convert.ToString(n.Second, 2).PadLeft(6, '0')}"; }, l); return WidgetUtil.Center(t); });
        Add("date_full", "תאריך", "זמן", 240, 110, (w, l) => { var t = WidgetUtil.Big("", 20); WidgetUtil.Live(t, 60, () => t.Text = DateTime.Now.ToString("dddd\ndd MMMM yyyy"), l); return WidgetUtil.Center(t); });
        Add("day_of_week", "יום בשבוע", "זמן", 200, 110, (w, l) => { var t = WidgetUtil.Big("", 26); WidgetUtil.Live(t, 60, () => t.Text = DateTime.Now.ToString("dddd"), l); return WidgetUtil.Center(t); });
        Add("week_number", "מספר שבוע", "זמן", 180, 110, (w, l) => { var t = WidgetUtil.Big("", 34); WidgetUtil.Live(t, 300, () => t.Text = "שבוע " + System.Globalization.ISOWeek.GetWeekOfYear(DateTime.Now), l); return WidgetUtil.Center(t); });
        Add("day_progress", "התקדמות היום", "זמן", 240, 110, (w, l) => Progress(w, l, "היום", () => (DateTime.Now.TimeOfDay.TotalSeconds / 86400.0) * 100));
        Add("year_progress", "התקדמות השנה", "זמן", 240, 110, (w, l) => Progress(w, l, "השנה", () => (DateTime.Now.DayOfYear / (DateTime.IsLeapYear(DateTime.Now.Year) ? 366.0 : 365.0)) * 100));
        Add("month_progress", "התקדמות החודש", "זמן", 240, 110, (w, l) => Progress(w, l, "החודש", () => ((double)DateTime.Now.Day / DateTime.DaysInMonth(DateTime.Now.Year, DateTime.Now.Month)) * 100));
        Add("uptime", "זמן פעילות", "זמן", 240, 110, (w, l) => { var t = WidgetUtil.Big("", 20); WidgetUtil.Live(t, 5, () => t.Text = TimeSpan.FromMilliseconds(Environment.TickCount64).ToString(@"d\d\ hh\:mm\:ss"), l); return WidgetUtil.Center(t); });
        Add("unix_time", "זמן Unix", "זמן", 240, 100, (w, l) => { var t = WidgetUtil.Big("", 20); WidgetUtil.Live(t, 1, () => t.Text = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), l); return WidgetUtil.Center(t); });
        Add("world_clock", "שעון עולמי", "זמן", 240, 120, (w, l) => { var t = WidgetUtil.Big("", 24); int off = int.TryParse(w.Get("offset", "0"), out var o) ? o : 0; WidgetUtil.Live(t, 1, () => t.Text = DateTime.UtcNow.AddHours(off).ToString("HH:mm") + $"\nUTC{(off >= 0 ? "+" : "")}{off}", l); return WidgetUtil.Center(t); });
        Add("countdown", "ספירה לאחור", "זמן", 260, 120, (w, l) => Countdown(w, l));
        Add("stopwatch", "שעון עצר", "זמן", 240, 140, (w, l) => Stopwatch(w, l));
        Add("pomodoro", "פומודורו", "זמן", 240, 150, (w, l) => Pomodoro(w, l));

        // ===== מערכת =====
        Add("cpu", "ניצול מעבד", "מערכת", 220, 130, (w, l) => WidgetUtil.Metric(w, "מעבד", l, v => $"{v:N0}%", () => 12, null));
        Add("gpu", "ניצול GPU", "מערכת", 220, 130, (w, l) => WidgetUtil.Metric(w, "GPU", l, v => $"{v:N0}%", () => 5, null));
        Add("ram", "זיכרון", "מערכת", 220, 130, (w, l) => RamWidget(w, l));
        Add("disk_c", "דיסק C", "מערכת", 240, 130, (w, l) => DiskWidget(w, l, "C:\\"));
        Add("disk_all", "כל הדיסקים", "מערכת", 260, 170, (w, l) => DiskAll(w, l));
        Add("net_speed", "מהירות רשת", "מערכת", 240, 120, (w, l) => NetWidget(w, l));
        Add("battery", "סוללה", "מערכת", 200, 120, (w, l) => BatteryWidget(w, l));
        Add("process_count", "מספר תהליכים", "מערכת", 200, 110, (w, l) => { var t = WidgetUtil.Big("", 30); WidgetUtil.Live(t, 3, () => t.Text = Process.GetProcesses().Length.ToString(), l); return WidgetUtil.Center(new TextBlock { Text = "תהליכים", Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Center }, t); });
        Add("sys_info", "מידע מערכת", "מערכת", 260, 130, (w, l) => WidgetUtil.Center(new TextBlock { Text = $"{Environment.MachineName}\n{Environment.OSVersion.VersionString}\n{Environment.ProcessorCount} ליבות", TextAlignment = TextAlignment.Center, Opacity = 0.9 }));
        Add("computer_name", "שם מחשב", "מערכת", 220, 100, (w, l) => WidgetUtil.Center(WidgetUtil.Big(Environment.MachineName, 22)));
        Add("ip_address", "כתובת IP", "מערכת", 240, 100, (w, l) => { var t = WidgetUtil.Big("", 20); WidgetUtil.Live(t, 30, () => t.Text = GetIp(), l); return WidgetUtil.Center(t); });

        // ===== פרודוקטיביות =====
        Add("sticky_note", "פתק דביק", "פרודוקטיביות", 240, 180, (w, l) => StickyNote(w, l));
        Add("todo", "רשימת מטלות", "פרודוקטיביות", 240, 220, (w, l) => Todo(w, l));
        Add("counter", "מונה", "פרודוקטיביות", 200, 150, (w, l) => Counter(w, l));
        Add("quick_launch", "הפעלה מהירה", "פרודוקטיביות", 240, 150, (w, l) => QuickLaunch(w, l));
        Add("folder_shortcut", "קיצור לתיקייה", "פרודוקטיביות", 220, 110, (w, l) => { var b = new Button { Content = w.Get("label", "פתח תיקייה"), HorizontalAlignment = HorizontalAlignment.Center }; b.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(w.Get("path", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))) { UseShellExecute = true }); } catch { } }; return WidgetUtil.Center(b); });
        Add("search_web", "חיפוש רשת", "פרודוקטיביות", 260, 110, (w, l) => SearchWeb(w, l));
        Add("quote", "ציטוט יומי", "פרודוקטיביות", 280, 150, (w, l) => { var t = new TextBlock { Text = Quote(), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, FontStyle = Windows.UI.Text.FontStyle.Italic, VerticalAlignment = VerticalAlignment.Center }; return WidgetUtil.Center(t); });
        Add("motivational", "מוטיבציה", "פרודוקטיביות", 280, 140, (w, l) => WidgetUtil.Center(new TextBlock { Text = Quote(), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold }));
        Add("habit_week", "מעקב שבועי", "פרודוקטיביות", 280, 130, (w, l) => HabitWeek(w, l));
        Add("label", "תווית טקסט", "פרודוקטיביות", 220, 110, (w, l) => WidgetUtil.Center(WidgetUtil.Big(w.Get("text", "טקסט"), 24)));
        Add("timer_simple", "טיימר", "פרודוקטיביות", 240, 150, (w, l) => Pomodoro(w, l));

        // ===== ויזואלי =====
        Add("image_frame", "מסגרת תמונה", "ויזואלי", 240, 200, (w, l) => ImageFrame(w, l));
        Add("color_of_day", "צבע היום", "ויזואלי", 200, 140, (w, l) => { var c = ColorOfDay(); var r = new Border { CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(c), Child = new TextBlock { Text = $"#{c.R:X2}{c.G:X2}{c.B:X2}", Foreground = new SolidColorBrush(Colors.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6) } }; return r; });
        Add("dice", "קובייה", "ויזואלי", 160, 160, (w, l) => Dice(w, l));
        Add("random_picker", "בוחר אקראי", "ויזואלי", 240, 150, (w, l) => RandomPicker(w, l));
        Add("progress_ring", "טבעת התקדמות", "ויזואלי", 180, 180, (w, l) => { double p = double.TryParse(w.Get("pct", "60"), out var x) ? x : 60; var ring = new ProgressRing { IsActive = true, Value = p, IsIndeterminate = false, Width = 90, Height = 90, Foreground = new SolidColorBrush(WidgetUtil.Hex(w.Accent)) }; return WidgetUtil.Center(ring, new TextBlock { Text = $"{p:N0}%", HorizontalAlignment = HorizontalAlignment.Center }); });
        Add("gradient_panel", "פאנל גרדיאנט", "ויזואלי", 220, 140, (w, l) => new Border { CornerRadius = new CornerRadius(10), Background = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1), GradientStops = { new GradientStop { Color = WidgetUtil.Hex(w.Accent), Offset = 0 }, new GradientStop { Color = Colors.Black, Offset = 1 } } } });
        Add("moon_phase", "שלב הירח", "ויזואלי", 200, 130, (w, l) => WidgetUtil.Center(new TextBlock { Text = MoonName(), FontSize = 20, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }, new TextBlock { Text = $"{MoonPhase() * 100:N0}% מהמחזור", Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Center }));
        Add("banner", "באנר", "ויזואלי", 300, 100, (w, l) => WidgetUtil.Center(new TextBlock { Text = w.Get("text", "WinX"), FontSize = 30, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(WidgetUtil.Hex(w.Accent)) }));

        // ===== כלים =====
        Add("calc_mini", "מחשבון מהיר", "כלים", 240, 150, (w, l) => CalcMini(w, l));
        Add("temp_manual", "טמפרטורה", "כלים", 200, 120, (w, l) => WidgetUtil.Center(WidgetUtil.Big(w.Get("temp", "20") + "°", 34), new TextBlock { Text = w.Get("city", "מקומי"), Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Center }));
        Add("battery_ring", "סוללה (טבעת)", "כלים", 160, 160, (w, l) => BatteryRing(w, l));

        // ===== פיד (Live Feed) =====
        Add("feed_headlines", "כותרות מתחלפות", "עדכונים", 300, 110, (w, l) => FeedHeadlines(w, l));
        Add("feed_breaking", "מבזק אחרון", "עדכונים", 300, 130, (w, l) => FeedBreaking(w, l));
        Add("feed_top", "חמש הכותרות המובילות", "עדכונים", 300, 180, (w, l) => FeedTop(w, l));
        Add("feed_source", "מקור נבחר", "עדכונים", 300, 180, (w, l) => FeedBySource(w, l));
        Add("feed_media", "תמונה ומדיה", "עדכונים", 300, 220, (w, l) => FeedMedia(w, l));

        // ===== מזג אוויר (Open-Meteo, ללא מפתח) =====
        Add("weather", "מזג אוויר", "מערכת", 240, 150, (w, l) => Weather(w, l));

        return list;
    }

    // ---------- בונים ----------
    private static FrameworkElement Progress(WidgetInstance w, bool live, string label, Func<double> pct)
    {
        var t = new TextBlock { Text = label, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
        var v = WidgetUtil.Big("", 22);
        var bar = new ProgressBar { Maximum = 100, Height = 10, Foreground = new SolidColorBrush(WidgetUtil.Hex(w.Accent)) };
        var panel = WidgetUtil.Center(t, v, bar);
        WidgetUtil.Live(panel, 30, () => { double p = pct(); bar.Value = p; v.Text = $"{p:N0}%"; }, live);
        return panel;
    }

    private static FrameworkElement AnalogClock(WidgetInstance w, bool live)
    {
        var canvas = new Canvas { Width = 150, Height = 150 };
        canvas.Children.Add(new Ellipse { Width = 150, Height = 150, Stroke = new SolidColorBrush(WidgetUtil.Hex(w.Accent)), StrokeThickness = 3 });
        var hour = new Line { Stroke = new SolidColorBrush(Colors.White), StrokeThickness = 4 };
        var min = new Line { Stroke = new SolidColorBrush(Colors.White), StrokeThickness = 3 };
        var sec = new Line { Stroke = new SolidColorBrush(WidgetUtil.Hex(w.Accent)), StrokeThickness = 1.5 };
        canvas.Children.Add(hour); canvas.Children.Add(min); canvas.Children.Add(sec);
        double cx = 75, cy = 75;
        void Hand(Line ln, double angleDeg, double len) { double a = (angleDeg - 90) * Math.PI / 180; ln.X1 = cx; ln.Y1 = cy; ln.X2 = cx + len * Math.Cos(a); ln.Y2 = cy + len * Math.Sin(a); }
        WidgetUtil.Live(canvas, 1, () =>
        {
            var n = DateTime.Now;
            Hand(hour, (n.Hour % 12 + n.Minute / 60.0) * 30, 38);
            Hand(min, n.Minute * 6, 54);
            Hand(sec, n.Second * 6, 60);
        }, live);
        return WidgetUtil.Center(canvas);
    }

    private static FrameworkElement Countdown(WidgetInstance w, bool live)
    {
        var t = WidgetUtil.Big("", 22);
        var label = new TextBlock { Text = w.Get("label", "אירוע"), Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
        var panel = WidgetUtil.Center(label, t);
        WidgetUtil.Live(panel, 30, () =>
        {
            if (DateTime.TryParse(w.Get("date", ""), out var target))
            {
                var left = target - DateTime.Now;
                t.Text = left.TotalSeconds > 0 ? $"{(int)left.TotalDays} ימים" : "הגיע!";
            }
            else t.Text = "הגדר תאריך";
        }, live);
        return panel;
    }

    private static FrameworkElement Stopwatch(WidgetInstance w, bool live)
    {
        var sw = new System.Diagnostics.Stopwatch();
        var t = WidgetUtil.Big("00:00:00", 24);
        var start = new Button { Content = new FontIcon { Glyph = "", FontSize = 14 } };
        var stop = new Button { Content = new FontIcon { Glyph = "", FontSize = 14 } };
        var reset = new Button { Content = new FontIcon { Glyph = "", FontSize = 14 } };
        start.Click += (_, _) => sw.Start(); stop.Click += (_, _) => sw.Stop(); reset.Click += (_, _) => { sw.Reset(); t.Text = "00:00:00"; };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center, Children = { start, stop, reset } };
        var panel = WidgetUtil.Center(t, bar);
        WidgetUtil.Live(panel, 0.2, () => { if (sw.IsRunning) t.Text = sw.Elapsed.ToString(@"hh\:mm\:ss"); }, live);
        return panel;
    }

    private static FrameworkElement Pomodoro(WidgetInstance w, bool live)
    {
        DateTime? target = null;
        int minutes = int.TryParse(w.Get("minutes", "25"), out var m) ? m : 25;
        var t = WidgetUtil.Big($"{minutes}:00", 26);
        var startBtn = new Button { Content = "התחל" };
        startBtn.Click += (_, _) => target = DateTime.Now.AddMinutes(minutes);
        var panel = WidgetUtil.Center(t, startBtn);
        WidgetUtil.Live(panel, 0.5, () =>
        {
            if (target.HasValue)
            {
                var left = target.Value - DateTime.Now;
                t.Text = left.TotalSeconds > 0 ? left.ToString(@"mm\:ss") : "סיום!";
            }
        }, live);
        return panel;
    }

    private static FrameworkElement RamWidget(WidgetInstance w, bool live)
    {
        var t = new TextBlock { Text = "זיכרון", Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
        var v = WidgetUtil.Big("—", 22);
        var bar = new ProgressBar { Maximum = 100, Height = 8, Foreground = new SolidColorBrush(WidgetUtil.Hex(w.Accent)) };
        var panel = WidgetUtil.Center(t, v, bar);
        System.Diagnostics.PerformanceCounter? pc = null;
        double total = 0;
        if (live) { try { pc = new("Memory", "Available MBytes"); total = TotalRam(); } catch { } }
        panel.Unloaded += (_, _) => { try { pc?.Dispose(); } catch { } };
        WidgetUtil.Live(panel, 2, () =>
        {
            if (!live || pc == null) { v.Text = "8.0 / 16.0 GB"; bar.Value = 50; return; }
            double avail = pc.NextValue();
            if (total > 0) { double used = total - avail; bar.Value = Math.Clamp(used / total * 100, 0, 100); v.Text = $"{used / 1024:N1}/{total / 1024:N1} GB"; }
            else v.Text = $"{avail:N0} MB פנוי";
        }, live);
        return panel;
    }

    private static FrameworkElement DiskWidget(WidgetInstance w, bool live, string drive)
    {
        var t = new TextBlock { Text = "דיסק " + drive, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
        var v = WidgetUtil.Big("—", 18);
        var bar = new ProgressBar { Maximum = 100, Height = 8, Foreground = new SolidColorBrush(WidgetUtil.Hex(w.Accent)) };
        var panel = WidgetUtil.Center(t, v, bar);
        WidgetUtil.Live(panel, 10, () =>
        {
            try { var d = new System.IO.DriveInfo(drive); if (d.IsReady) { double tot = d.TotalSize, free = d.AvailableFreeSpace; bar.Value = (tot - free) / tot * 100; v.Text = $"{free / 1e9:N0} GB פנוי"; } }
            catch { v.Text = "לא זמין"; }
        }, live);
        return panel;
    }

    private static FrameworkElement DiskAll(WidgetInstance w, bool live)
    {
        var sp = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        try
        {
            foreach (var d in System.IO.DriveInfo.GetDrives().Where(d => d.IsReady).Take(4))
                sp.Children.Add(new TextBlock { Text = $"{d.Name} {d.AvailableFreeSpace / 1e9:N0}/{d.TotalSize / 1e9:N0} GB", FontSize = 13 });
        }
        catch { }
        return sp;
    }

    private static FrameworkElement NetWidget(WidgetInstance w, bool live)
    {
        var t = new TextBlock { Text = "רשת", Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
        var v = WidgetUtil.Big("—", 20);
        var panel = WidgetUtil.Center(t, v);
        System.Diagnostics.PerformanceCounter[] counters = Array.Empty<System.Diagnostics.PerformanceCounter>();
        if (live)
        {
            try
            {
                var cat = new System.Diagnostics.PerformanceCounterCategory("Network Interface");
                counters = cat.GetInstanceNames().Where(n => !n.Contains("Loopback")).Select(n => { var c = new System.Diagnostics.PerformanceCounter("Network Interface", "Bytes Total/sec", n); c.NextValue(); return c; }).ToArray();
            }
            catch { }
        }
        panel.Unloaded += (_, _) => { foreach (var c in counters) try { c.Dispose(); } catch { } };
        WidgetUtil.Live(panel, 1.5, () =>
        {
            if (!live) { v.Text = "2.4 Mbps"; return; }
            double b = 0; foreach (var c in counters) try { b += c.NextValue(); } catch { }
            double bits = b * 8;
            v.Text = bits >= 1e6 ? $"{bits / 1e6:N1} Mbps" : $"{bits / 1e3:N0} Kbps";
        }, live);
        return panel;
    }

    private static FrameworkElement BatteryWidget(WidgetInstance w, bool live)
    {
        var t = WidgetUtil.Big("—", 30);
        var panel = WidgetUtil.Center(new TextBlock { Text = "סוללה", Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Center }, t);
        WidgetUtil.Live(panel, 10, () => t.Text = BatteryText(), live);
        return panel;
    }

    private static FrameworkElement BatteryRing(WidgetInstance w, bool live)
    {
        var ring = new ProgressRing { IsIndeterminate = false, Value = 50, Width = 90, Height = 90, Foreground = new SolidColorBrush(WidgetUtil.Hex(w.Accent)) };
        var t = new TextBlock { Text = "—", HorizontalAlignment = HorizontalAlignment.Center };
        var panel = WidgetUtil.Center(ring, t);
        WidgetUtil.Live(panel, 10, () =>
        {
            try { int pct = Windows.System.Power.PowerManager.RemainingChargePercent; ring.Value = Math.Clamp(pct, 0, 100); t.Text = BatteryText(); }
            catch { ring.Value = 50; t.Text = "—"; }
        }, live);
        return panel;
    }

    private static string BatteryText()
    {
        try
        {
            if (Windows.System.Power.PowerManager.BatteryStatus == Windows.System.Power.BatteryStatus.NotPresent)
                return "חשמל";
            return Windows.System.Power.PowerManager.RemainingChargePercent + "%";
        }
        catch { return "—"; }
    }

    private static FrameworkElement StickyNote(WidgetInstance w, bool live)
    {
        var box = new TextBox { Text = w.Get("text", ""), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0), Background = new SolidColorBrush(Colors.Transparent), VerticalAlignment = VerticalAlignment.Stretch, PlaceholderText = "כתוב כאן..." };
        box.TextChanged += (_, _) => { w.Set("text", box.Text); WidgetService.Instance.Save(); };
        return box;
    }

    private static FrameworkElement Todo(WidgetInstance w, bool live)
    {
        var items = w.Get("items", "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        var sp = new StackPanel { Spacing = 2 };
        var panel = new StackPanel { Spacing = 4 };
        void Rebuild()
        {
            sp.Children.Clear();
            foreach (var it in items.ToList())
            {
                var cb = new CheckBox { Content = it.TrimStart('✓', ' '), IsChecked = it.StartsWith("✓") };
                cb.Checked += (_, _) => { int i = items.IndexOf(it); if (i >= 0) items[i] = "✓ " + cb.Content; w.Set("items", string.Join("\n", items)); WidgetService.Instance.Save(); };
                sp.Children.Add(cb);
            }
        }
        var add = new TextBox { PlaceholderText = "מטלה חדשה + Enter" };
        add.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter && add.Text.Trim().Length > 0) { items.Add(add.Text.Trim()); add.Text = ""; w.Set("items", string.Join("\n", items)); WidgetService.Instance.Save(); Rebuild(); } };
        Rebuild();
        panel.Children.Add(add); panel.Children.Add(new ScrollViewer { Content = sp, MaxHeight = 150 });
        return panel;
    }

    private static FrameworkElement Counter(WidgetInstance w, bool live)
    {
        int val = int.TryParse(w.Get("value", "0"), out var v) ? v : 0;
        var num = WidgetUtil.Big(val.ToString(), 36);
        var minus = new Button { Content = "−", Width = 44 }; var plus = new Button { Content = "+", Width = 44 };
        void Save() { w.Set("value", val.ToString()); WidgetService.Instance.Save(); num.Text = val.ToString(); }
        minus.Click += (_, _) => { val--; Save(); }; plus.Click += (_, _) => { val++; Save(); };
        return WidgetUtil.Center(num, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Children = { minus, plus } });
    }

    private static FrameworkElement QuickLaunch(WidgetInstance w, bool live)
    {
        var sp = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        foreach (var path in w.Get("apps", "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var b = new Button { Content = System.IO.Path.GetFileNameWithoutExtension(path), HorizontalAlignment = HorizontalAlignment.Stretch };
            b.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { } };
            sp.Children.Add(b);
        }
        if (sp.Children.Count == 0) sp.Children.Add(new TextBlock { Text = "הגדר תוכנות בעריכה", Opacity = 0.6, HorizontalAlignment = HorizontalAlignment.Center });
        return sp;
    }

    private static FrameworkElement SearchWeb(WidgetInstance w, bool live)
    {
        var box = new AutoSuggestBox { PlaceholderText = "חיפוש בגוגל...", QueryIcon = new SymbolIcon(Symbol.Find) };
        box.QuerySubmitted += (_, e) => { try { Process.Start(new ProcessStartInfo("https://www.google.com/search?q=" + Uri.EscapeDataString(e.QueryText)) { UseShellExecute = true }); } catch { } };
        return WidgetUtil.Center(box);
    }

    private static FrameworkElement HabitWeek(WidgetInstance w, bool live)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
        string[] days = { "א", "ב", "ג", "ד", "ה", "ו", "ש" };
        var state = w.Get("days", "0000000").PadRight(7, '0').ToCharArray();
        for (int i = 0; i < 7; i++)
        {
            int idx = i;
            var cb = new ToggleButton { Content = days[i], Width = 32, Height = 32, IsChecked = state[i] == '1' };
            cb.Click += (_, _) => { state[idx] = cb.IsChecked == true ? '1' : '0'; w.Set("days", new string(state)); WidgetService.Instance.Save(); };
            sp.Children.Add(cb);
        }
        return WidgetUtil.Center(sp);
    }

    private static FrameworkElement ImageFrame(WidgetInstance w, bool live)
    {
        var grid = new Grid();
        var path = w.Get("path", "");
        if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
        {
            try { grid.Children.Add(new Image { Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(path)), Stretch = Stretch.UniformToFill }); }
            catch { }
        }
        else grid.Children.Add(new TextBlock { Text = "בחר תמונה בעריכה", Opacity = 0.6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        return grid;
    }

    private static FrameworkElement Dice(WidgetInstance w, bool live)
    {
        var num = WidgetUtil.Big("?", 44);
        var btn = new Button { Content = "הטל קובייה", HorizontalAlignment = HorizontalAlignment.Center };
        var rnd = new Random();
        btn.Click += (_, _) => num.Text = rnd.Next(1, 7).ToString();
        return WidgetUtil.Center(num, btn);
    }

    private static FrameworkElement RandomPicker(WidgetInstance w, bool live)
    {
        var res = WidgetUtil.Big("—", 22);
        var btn = new Button { Content = "בחר", HorizontalAlignment = HorizontalAlignment.Center };
        var rnd = new Random();
        btn.Click += (_, _) => { var opts = w.Get("options", "").Split('\n', StringSplitOptions.RemoveEmptyEntries); if (opts.Length > 0) res.Text = opts[rnd.Next(opts.Length)]; };
        return WidgetUtil.Center(res, btn);
    }

    private static FrameworkElement CalcMini(WidgetInstance w, bool live)
    {
        var inp = new TextBox { PlaceholderText = "2+2*3" };
        var res = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, FontSize = 20, FontWeight = FontWeights.SemiBold };
        inp.TextChanged += (_, _) => { try { res.Text = Eval(inp.Text).ToString("G6"); } catch { res.Text = ""; } };
        return WidgetUtil.Center(inp, res);
    }

    // ---------- פיד ----------
    private static FrameworkElement FeedHeadlines(WidgetInstance w, bool live)
    {
        var t = new TextBlock { FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis };
        var src = new TextBlock { Opacity = 0.6, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center };
        var panel = WidgetUtil.Center(t, src);
        int idx = 0;
        WidgetUtil.Live(panel, 5, () =>
        {
            var items = FeedService.Instance.Query().Take(10).ToList();
            if (items.Count == 0) { t.Text = "אין עדכונים"; src.Text = ""; return; }
            var it = items[idx % items.Count]; idx++;
            t.Text = it.Title; src.Text = it.SourceName + " · " + FeedReaderPage.Ago(it.Published);
        }, live);
        return panel;
    }

    private static FrameworkElement FeedBreaking(WidgetInstance w, bool live)
    {
        var tag = new Border { Background = new SolidColorBrush(WidgetUtil.Hex("#D32F2F")), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 2, 8, 2), HorizontalAlignment = HorizontalAlignment.Center, Child = new TextBlock { Text = "מבזק", Foreground = new SolidColorBrush(Colors.White), FontWeight = FontWeights.Bold, FontSize = 12 } };
        var t = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis };
        var panel = WidgetUtil.Center(tag, t);
        WidgetUtil.Live(panel, 20, () => { var it = FeedService.Instance.Query().FirstOrDefault(); t.Text = it?.Title ?? "אין עדכונים"; }, live);
        return panel;
    }

    private static FrameworkElement FeedTop(WidgetInstance w, bool live)
    {
        var sp = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        void Fill()
        {
            sp.Children.Clear();
            foreach (var it in FeedService.Instance.Query().Take(5))
            {
                var tb = new TextBlock { Text = "• " + it.Title, FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis };
                sp.Children.Add(tb);
            }
            if (sp.Children.Count == 0) sp.Children.Add(new TextBlock { Text = "אין עדכונים", Opacity = 0.6 });
        }
        WidgetUtil.Live(sp, 30, Fill, live);
        return sp;
    }

    private static FrameworkElement FeedBySource(WidgetInstance w, bool live)
    {
        var sp = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        void Fill()
        {
            sp.Children.Clear();
            var srcId = w.Get("sourceId", "");
            var items = string.IsNullOrEmpty(srcId) ? FeedService.Instance.Query() : FeedService.Instance.Query(sourceIds: new[] { srcId });
            foreach (var it in items.Take(5))
                sp.Children.Add(new TextBlock { Text = "• " + it.Title, FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis });
            if (sp.Children.Count == 0) sp.Children.Add(new TextBlock { Text = "הגדר מקור (sourceId) בעריכה", Opacity = 0.6, TextWrapping = TextWrapping.Wrap });
        }
        WidgetUtil.Live(sp, 30, Fill, live);
        return sp;
    }

    private static FrameworkElement FeedMedia(WidgetInstance w, bool live)
    {
        var img = new Image { Stretch = Stretch.UniformToFill, MinHeight = 120 };
        var t = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 6, 0, 0) };
        var panel = new StackPanel { Spacing = 2 };
        panel.Children.Add(new Border { CornerRadius = new CornerRadius(8), Child = img, Height = 120 });
        panel.Children.Add(t);
        WidgetUtil.Live(panel, 30, () =>
        {
            var it = FeedService.Instance.Query().FirstOrDefault(i => !string.IsNullOrEmpty(i.ImageUrl)) ?? FeedService.Instance.Query().FirstOrDefault();
            if (it == null) { t.Text = "אין עדכונים"; return; }
            t.Text = it.Title;
            if (!string.IsNullOrEmpty(it.ImageUrl)) { try { img.Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(it.ImageUrl)); } catch { } }
        }, live);
        return panel;
    }

    // ---------- מזג אוויר ----------
    private static readonly HttpClient _weatherHttp = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static FrameworkElement Weather(WidgetInstance w, bool live)
    {
        var city = new TextBlock { Text = w.Get("city", "ירושלים"), Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
        var temp = WidgetUtil.Big("—", 34);
        var desc = new TextBlock { Opacity = 0.8, HorizontalAlignment = HorizontalAlignment.Center };
        var panel = WidgetUtil.Center(city, temp, desc);
        async void Update()
        {
            try
            {
                double lat = double.TryParse(w.Get("lat", "31.78"), out var la) ? la : 31.78;
                double lon = double.TryParse(w.Get("lon", "35.21"), out var lo) ? lo : 35.21;
                var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,weather_code";
                var json = await _weatherHttp.GetStringAsync(url);
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                var cur = doc.RootElement.GetProperty("current");
                double tC = cur.GetProperty("temperature_2m").GetDouble();
                int code = cur.GetProperty("weather_code").GetInt32();
                temp.Text = $"{tC:N0}°";
                desc.Text = WeatherDesc(code);
            }
            catch { temp.Text = "—"; desc.Text = "לא זמין (אין רשת)"; }
        }
        if (live) { Update(); var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(20) }; t.Tick += (_, _) => Update(); panel.Unloaded += (_, _) => t.Stop(); t.Start(); }
        else { temp.Text = "21°"; desc.Text = "בהיר"; }
        return panel;
    }

    private static string WeatherDesc(int code) => code switch
    {
        0 => "בהיר", 1 or 2 => "מעונן חלקית", 3 => "מעונן",
        45 or 48 => "ערפל", >= 51 and <= 67 => "גשם", >= 71 and <= 77 => "שלג",
        >= 80 and <= 82 => "ממטרים", >= 95 => "סופת רעמים", _ => "—"
    };

    // ---------- עזרים ----------
    private static double TotalRam()
    {
        try { using var s = new System.Management.ManagementObjectSearcher("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem"); foreach (System.Management.ManagementObject mo in s.Get()) return Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1024d; }
        catch { } return 0;
    }

    private static string GetIp()
    {
        try
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                if (ni.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("127."))
                            return a.Address.ToString();
        }
        catch { } return "—";
    }

    private static readonly string[] _quotes = {
        "ההצלחה היא סך כל המאמצים הקטנים שחוזרים על עצמם יום אחר יום.",
        "הדרך הטובה ביותר לחזות את העתיד היא ליצור אותו.",
        "אל תספור את הימים, גרום לימים להיספר.",
        "מי שמזיז הרים מתחיל בהזזת אבנים קטנות.",
        "משמעת היא הגשר בין מטרות להישגים.",
        "כל מומחה היה פעם מתחיל.",
        "התחל במקום בו אתה נמצא, השתמש במה שיש לך, עשה מה שאתה יכול."
    };
    private static string Quote() => _quotes[DateTime.Now.DayOfYear % _quotes.Length];

    private static Color ColorOfDay()
    {
        var r = new Random(DateTime.Now.DayOfYear);
        return Color.FromArgb(255, (byte)r.Next(60, 230), (byte)r.Next(60, 230), (byte)r.Next(60, 230));
    }

    private static string MoonName()
    {
        double phase = MoonPhase();
        return phase switch
        {
            < 0.03 or > 0.97 => "ירח חדש",
            < 0.22 => "סהרון גובר",
            < 0.28 => "רבע ראשון",
            < 0.47 => "גיבן גובר",
            < 0.53 => "ירח מלא",
            < 0.72 => "גיבן מתמעט",
            < 0.78 => "רבע אחרון",
            _ => "סהרון מתמעט"
        };
    }
    private static double MoonPhase()
    {
        var now = DateTime.UtcNow;
        var known = new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);
        double days = (now - known).TotalDays;
        double lunations = days / 29.53058867;
        return lunations - Math.Floor(lunations);
    }

    private static double Eval(string expr)
    {
        // מחשבון בסיסי: +,-,*,/ עם סדר פעולות, ללא סוגריים מקוננים מורכבים
        var dt = new System.Data.DataTable();
        var r = dt.Compute(expr, "");
        return Convert.ToDouble(r);
    }
}
