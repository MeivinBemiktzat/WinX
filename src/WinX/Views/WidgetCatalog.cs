using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

public sealed class WidgetDef
{
    public required string TypeId { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public int W { get; init; } = 240;
    public int H { get; init; } = 160;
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

    public static Color Hex(string hex)
    {
        try { hex = hex.TrimStart('#'); return Color.FromArgb(255, Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16)); }
        catch { return Colors.White; }
    }

    /// <summary>בונה ווידג'ט תמונתי: רקע חתוך (פינות מעוגלות) + שכבת נתונים בקואורדינטות הנכס.</summary>
    public static FrameworkElement Image(string asset, double natW, double natH, Action<Canvas, bool> place, bool live)
    {
        var grid = new Grid();
        try
        {
            var brush = new ImageBrush { ImageSource = new BitmapImage(new Uri($"ms-appx:///Assets/Widgets/{asset}.png")), Stretch = Stretch.Fill };
            grid.Children.Add(new Border { CornerRadius = new CornerRadius(18), Background = brush });
        }
        catch { grid.Background = new SolidColorBrush(Color.FromArgb(220, 24, 28, 48)); }

        var canvas = new Canvas { Width = natW, Height = natH };
        try { place(canvas, live); } catch (Exception ex) { Log.Error("Widget", ex); }
        grid.Children.Add(new Viewbox { Stretch = Stretch.Fill, Child = canvas });
        return grid;
    }

    public static TextBlock Txt(Canvas c, double x, double y, string text, double size, Color col, bool bold = false, double width = 0, TextAlignment align = TextAlignment.Left)
    {
        var tb = new TextBlock
        {
            Text = text, FontSize = size, Foreground = new SolidColorBrush(col),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            FlowDirection = FlowDirection.RightToLeft, TextAlignment = align
        };
        if (width > 0) { tb.Width = width; tb.TextAlignment = align; }
        Canvas.SetLeft(tb, x); Canvas.SetTop(tb, y); c.Children.Add(tb);
        return tb;
    }

    public static System.Diagnostics.PerformanceCounter? Counter(string cat, string ctr, string inst = "")
    {
        try
        {
            var c = string.IsNullOrEmpty(inst)
                ? new System.Diagnostics.PerformanceCounter(cat, ctr)
                : new System.Diagnostics.PerformanceCounter(cat, ctr, inst);
            c.NextValue(); return c;
        }
        catch { return null; }
    }

    public static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
}

public static class WidgetCatalog
{
    private static readonly Color White = Colors.White;
    private static readonly Color Dim = Color.FromArgb(210, 220, 230, 245);

    public static IReadOnlyList<WidgetDef> All => _all;
    public static WidgetDef? ById(string id) => _all.FirstOrDefault(d => d.TypeId == id);
    private static readonly List<WidgetDef> _all = Build();

    private static List<WidgetDef> Build()
    {
        var list = new List<WidgetDef>();
        void Add(string id, string name, string cat, double nw, double nh, Action<Canvas, bool> place)
            => list.Add(new WidgetDef { TypeId = id, Name = name, Category = cat, W = (int)(nw * 0.58), H = (int)(nh * 0.58), Build = (w, l) => WidgetUtil.Image(id, nw, nh, place, l) });

        // ===================== זמן =====================
        Add("clock_analog", "שעון אנלוגי", "זמן", 376, 350, AnalogClock);
        Add("clock_digital", "שעון דיגיטלי", "זמן", 394, 350, DigitalClock);
        Add("worldclock", "שעון עולמי", "זמן", 472, 358, WorldClock);
        Add("stopwatch", "שעון עצר", "זמן", 303, 358, StopwatchW);
        Add("calendar", "לוח שנה", "זמן", 430, 350, CalendarW);

        // ===================== מידע =====================
        Add("weather", "מזג אוויר", "מידע", 398, 350, Weather);
        Add("schedule", "סדר יום", "מידע", 502, 358, Schedule);
        Add("todo", "רשימת משימות", "מידע", 468, 258, Todo);
        Add("notes", "פתקים", "מידע", 460, 258, Notes);
        Add("contacts", "קשר מהיר", "מידע", 457, 246, Contacts);
        Add("profile", "פרופיל מערכת", "מידע", 683, 246, Profile);

        // ===================== ניטור =====================
        Add("cpu", "ניטור מעבד", "ניטור", 654, 258, Cpu);
        Add("ram", "ניטור זיכרון", "ניטור", 468, 240, Ram);
        Add("disk", "ניטור דיסק", "ניטור", 460, 240, Disk);
        Add("battery", "סוללה", "ניטור", 473, 254, Battery);
        Add("network", "ניטור רשת", "ניטור", 668, 254, Network);

        // ===================== כלים =====================
        Add("calculator", "מחשבון", "כלים", 323, 358, Calculator);
        Add("converter", "ממיר יחידות", "כלים", 472, 254, Converter);
        Add("folder", "תיקיות מועדפות", "כלים", 472, 246, Folders);

        // ===================== מדיה =====================
        Add("media", "נגן מדיה", "מדיה", 677, 240, Media);

        return list;
    }

    // ===================== זמן =====================
    private static void AnalogClock(Canvas c, bool live)
    {
        double cx = 188, cy = 165;
        var hour = new Line { Stroke = new SolidColorBrush(White), StrokeThickness = 9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        var min = new Line { Stroke = new SolidColorBrush(White), StrokeThickness = 6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        var sec = new Line { Stroke = new SolidColorBrush(Color.FromArgb(255, 235, 60, 60)), StrokeThickness = 2.5, StrokeStartLineCap = PenLineCap.Round };
        c.Children.Add(hour); c.Children.Add(min); c.Children.Add(sec);
        c.Children.Add(new Ellipse { Width = 16, Height = 16, Fill = new SolidColorBrush(White) }.Pos(cx - 8, cy - 8));
        c.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromArgb(255, 235, 60, 60)) }.Pos(cx - 4, cy - 4));
        void Hand(Line ln, double ang, double len) { double a = (ang - 90) * Math.PI / 180; ln.X1 = cx; ln.Y1 = cy; ln.X2 = cx + len * Math.Cos(a); ln.Y2 = cy + len * Math.Sin(a); }
        WidgetUtil.Live(c, 1, () =>
        {
            var n = DateTime.Now;
            Hand(hour, (n.Hour % 12 + n.Minute / 60.0) * 30, 80);
            Hand(min, n.Minute * 6, 115);
            Hand(sec, n.Second * 6, 130);
        }, live);
    }

    private static void DigitalClock(Canvas c, bool live)
    {
        var time = WidgetUtil.Txt(c, 0, 95, "", 92, White, true, 394, TextAlignment.Center);
        var date = WidgetUtil.Txt(c, 0, 250, "", 26, Dim, false, 394, TextAlignment.Center);
        WidgetUtil.Live(c, 1, () => { var n = DateTime.Now; time.Text = n.ToString("HH:mm"); date.Text = n.ToString("dddd, d MMMM yyyy", new CultureInfo("he-IL")); }, live);
    }

    private static void WorldClock(Canvas c, bool live)
    {
        // שלוש שורות שעונים בצד ימין (ליד אייקוני השעון המצוירים)
        (string name, int off)[] zones = { ("לונדון", -2), ("פריז", -1), ("ניו יורק", -7) };
        var labels = new TextBlock[3]; var times = new TextBlock[3];
        double[] ys = { 52, 120, 188 };
        for (int i = 0; i < 3; i++)
        {
            labels[i] = WidgetUtil.Txt(c, 300, ys[i], zones[i].name, 20, White, true, 110, TextAlignment.Right);
            times[i] = WidgetUtil.Txt(c, 300, ys[i] + 26, "", 24, WidgetUtil.Hex("#7FD4FF"), true, 110, TextAlignment.Right);
        }
        WidgetUtil.Live(c, 1, () => { for (int i = 0; i < 3; i++) times[i].Text = DateTime.UtcNow.AddHours(zones[i].off).ToString("HH:mm"); }, live);
    }

    private static void StopwatchW(Canvas c, bool live)
    {
        var sw = new System.Diagnostics.Stopwatch();
        var disp = WidgetUtil.Txt(c, 0, 235, "00:00", 40, White, true, 303, TextAlignment.Center);
        // כפתור הפעלה/עצירה מעל החוגה
        var toggle = HitButton(c, 95, 70, 115, 115);
        toggle.Click += (_, _) => { if (sw.IsRunning) sw.Stop(); else sw.Start(); };
        var reset = HitButton(c, 40, 300, 90, 56); reset.Click += (_, _) => { sw.Reset(); disp.Text = "00:00"; };
        var stop = HitButton(c, 175, 300, 90, 56); stop.Click += (_, _) => sw.Stop();
        WidgetUtil.Live(c, 0.1, () => { if (sw.IsRunning) disp.Text = sw.Elapsed.ToString(sw.Elapsed.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss"); }, live);
    }

    private static void CalendarW(Canvas c, bool live)
    {
        var now = DateTime.Now;
        WidgetUtil.Txt(c, 0, 40, now.ToString("MMMM yyyy", new CultureInfo("he-IL")), 26, White, true, 430, TextAlignment.Center);
        string[] wd = { "א", "ב", "ג", "ד", "ה", "ו", "ש" };
        double gx = 35, gy = 95, cw = (430 - 70) / 7.0, ch = 34;
        for (int i = 0; i < 7; i++) WidgetUtil.Txt(c, gx + i * cw, gy, wd[i], 15, Dim, false, cw, TextAlignment.Center);
        var first = new DateTime(now.Year, now.Month, 1);
        int startCol = ((int)first.DayOfWeek); // Sunday=0 → col0=א
        int days = DateTime.DaysInMonth(now.Year, now.Month);
        for (int d = 1; d <= days; d++)
        {
            int idx = startCol + d - 1; int row = idx / 7, col = idx % 7;
            double x = gx + col * cw, y = gy + 28 + row * ch;
            bool today = d == now.Day;
            if (today)
                c.Children.Add(new Border { Width = 30, Height = 28, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(WidgetUtil.Hex("#2E86FF")) }.Pos(x + cw / 2 - 15, y - 2));
            WidgetUtil.Txt(c, x, y, d.ToString(), 15, today ? White : Dim, today, cw, TextAlignment.Center);
        }
    }

    // ===================== מידע =====================
    private static void Weather(Canvas c, bool live)
    {
        var temp = WidgetUtil.Txt(c, 200, 70, "--°", 70, White, true, 190, TextAlignment.Center);
        var desc = WidgetUtil.Txt(c, 200, 160, "", 20, Dim, false, 190, TextAlignment.Center);
        var tmin = WidgetUtil.Txt(c, 95, 285, "", 22, WidgetUtil.Hex("#7FD4FF"), true, 70, TextAlignment.Center);
        var tmax = WidgetUtil.Txt(c, 210, 285, "", 22, WidgetUtil.Hex("#FF8A8A"), true, 70, TextAlignment.Center);
        async void Update()
        {
            try
            {
                var w = (c.Parent as FrameworkElement);
                double lat = 31.78, lon = 35.21;
                var json = await WidgetUtil.Http.GetStringAsync($"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1");
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                var cur = doc.RootElement.GetProperty("current");
                temp.Text = $"{cur.GetProperty("temperature_2m").GetDouble():N0}°";
                desc.Text = WDesc(cur.GetProperty("weather_code").GetInt32());
                var daily = doc.RootElement.GetProperty("daily");
                tmin.Text = $"{daily.GetProperty("temperature_2m_min")[0].GetDouble():N0}°";
                tmax.Text = $"{daily.GetProperty("temperature_2m_max")[0].GetDouble():N0}°";
            }
            catch { temp.Text = "--°"; desc.Text = "לא זמין"; }
        }
        if (live) { Update(); var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(20) }; t.Tick += (_, _) => Update(); c.Unloaded += (_, _) => t.Stop(); t.Start(); }
        else { temp.Text = "22°"; desc.Text = "מעונן חלקית"; tmin.Text = "16°"; tmax.Text = "26°"; }
    }

    private static string WDesc(int code) => code switch
    { 0 => "בהיר", 1 or 2 => "מעונן חלקית", 3 => "מעונן", 45 or 48 => "ערפל", >= 51 and <= 67 => "גשם", >= 71 and <= 77 => "שלג", >= 80 and <= 82 => "ממטרים", >= 95 => "סופת רעמים", _ => "" };

    private static void Schedule(Canvas c, bool live)
    {
        // מיסוך אזור הרשת המצויר והצגת סדר יום אמיתי (נשמר מקומית לכל ווידג'ט)
        c.Children.Add(new Border { Width = 470, Height = 250, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromArgb(205, 18, 26, 54)) }.Pos(16, 40));
        WidgetUtil.Txt(c, 0, 50, DateTime.Now.ToString("dddd, d MMMM", new CultureInfo("he-IL")), 22, White, true, 502, TextAlignment.Center);
        var list = new StackPanel { Width = 450, Spacing = 4, FlowDirection = FlowDirection.RightToLeft };
        Canvas.SetLeft(list, 26); Canvas.SetTop(list, 90); c.Children.Add(list);
        var inst = CurrentInstance(c);
        void Render()
        {
            list.Children.Clear();
            var items = (inst?.Get("agenda", "") ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            foreach (var it in items.Take(4))
                list.Children.Add(new TextBlock { Text = "•  " + it, FontSize = 19, Foreground = new SolidColorBrush(White), TextTrimming = TextTrimming.CharacterEllipsis });
            if (items.Length == 0) list.Children.Add(new TextBlock { Text = "אין פריטים. לחץ + להוספה.", FontSize = 18, Foreground = new SolidColorBrush(Dim) });
        }
        var add = new Button { Content = "+", FontSize = 24, Width = 44, Height = 40, Background = new SolidColorBrush(Color.FromArgb(120, 46, 134, 255)), Foreground = new SolidColorBrush(White), BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(10) };
        Canvas.SetLeft(add, 229); Canvas.SetTop(add, 300); c.Children.Add(add);
        add.Click += async (_, _) =>
        {
            if (inst == null) return;
            var box = new TextBox { PlaceholderText = "פריט חדש", FlowDirection = FlowDirection.RightToLeft };
            var dlg = new ContentDialog { Title = "הוסף לסדר היום", Content = box, PrimaryButtonText = "הוסף", CloseButtonText = "ביטול", XamlRoot = c.XamlRoot };
            if (await dlg.ShowAsync() == ContentDialogResult.Primary && box.Text.Trim().Length > 0)
            { inst.Set("agenda", (inst.Get("agenda", "") + "\n" + box.Text.Trim()).Trim()); WidgetService.Instance.Save(); Render(); }
        };
        Render();
    }

    private static void Todo(Canvas c, bool live)
    {
        c.Children.Add(new Border { Width = 440, Height = 230, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromArgb(195, 16, 24, 52)) }.Pos(14, 16));
        var inst = CurrentInstance(c);
        var list = new StackPanel { Width = 420, Spacing = 2, FlowDirection = FlowDirection.RightToLeft };
        Canvas.SetLeft(list, 24); Canvas.SetTop(list, 26); c.Children.Add(list);
        var items = (inst?.Get("items", "") ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        void Save() { if (inst != null) { inst.Set("items", string.Join("\n", items)); WidgetService.Instance.Save(); } }
        void Render()
        {
            list.Children.Clear();
            foreach (var it in items.ToList())
            {
                var cb = new CheckBox { Content = it.TrimStart('✓', ' '), IsChecked = it.StartsWith("✓"), Foreground = new SolidColorBrush(White), MinWidth = 0 };
                cb.Checked += (_, _) => { int i = items.IndexOf(it); if (i >= 0) { items[i] = "✓ " + it.TrimStart('✓', ' '); Save(); } };
                cb.Unchecked += (_, _) => { int i = items.IndexOf(it); if (i >= 0) { items[i] = it.TrimStart('✓', ' '); Save(); } };
                list.Children.Add(cb);
            }
            var addRow = new TextBox { PlaceholderText = "משימה חדשה + Enter", FlowDirection = FlowDirection.RightToLeft, Background = new SolidColorBrush(Colors.Transparent), Foreground = new SolidColorBrush(White) };
            addRow.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter && addRow.Text.Trim().Length > 0) { items.Add(addRow.Text.Trim()); Save(); Render(); } };
            list.Children.Add(addRow);
        }
        Render();
    }

    private static void Notes(Canvas c, bool live)
    {
        var inst = CurrentInstance(c);
        // פתק צהוב (שמאל) ופתק ורוד (ימין) — טקסט כהה מעל
        var y = new TextBox { Width = 170, Height = 150, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0), Foreground = new SolidColorBrush(Color.FromArgb(255, 40, 30, 0)), FontWeight = FontWeights.SemiBold, FlowDirection = FlowDirection.RightToLeft, Text = inst?.Get("note1", "") ?? "" };
        var p = new TextBox { Width = 170, Height = 150, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0), Foreground = new SolidColorBrush(Color.FromArgb(255, 60, 10, 40)), FontWeight = FontWeights.SemiBold, FlowDirection = FlowDirection.RightToLeft, Text = inst?.Get("note2", "") ?? "" };
        y.TextChanged += (_, _) => { inst?.Set("note1", y.Text); WidgetService.Instance.Save(); };
        p.TextChanged += (_, _) => { inst?.Set("note2", p.Text); WidgetService.Instance.Save(); };
        c.Children.Add(y.Pos(40, 55)); c.Children.Add(p.Pos(255, 55));
    }

    private static void Contacts(Canvas c, bool live)
    {
        // שלושה אווטרים מצוירים → תוויות; שלושה אייקונים (טלפון/צ'אט/מייל) → פתיחת אפליקציות
        string[] names = { "משתמש 1", "משתמש 2", "משתמש 3" };
        double[] ys = { 40, 110, 180 };
        var inst = CurrentInstance(c);
        for (int i = 0; i < 3; i++)
            WidgetUtil.Txt(c, 150, ys[i] + 12, inst?.Get("c" + i, names[i]) ?? names[i], 20, White, true, 180, TextAlignment.Right);
        HitButton(c, 345, 40, 70, 55).Click += (_, _) => OpenUri("tel:");         // טלפון (Phone Link)
        HitButton(c, 345, 110, 70, 55).Click += (_, _) => OpenApp("ms-chat:");     // צ'אט
        HitButton(c, 345, 180, 70, 55).Click += (_, _) => OpenApp("mailto:");      // מייל
    }

    private static void Profile(Canvas c, bool live)
    {
        WidgetUtil.Txt(c, 20, 95, Environment.UserName, 22, White, true, 180, TextAlignment.Center);
        // שלושה פסי סטטיסטיקה מעל הפסים המצוירים: CPU / RAM / דיסק
        var labels = new[] { "מעבד", "זיכרון", "דיסק" };
        double[] ys = { 70, 120, 170 };
        var bars = new Rectangle[3];
        var vals = new TextBlock[3];
        for (int i = 0; i < 3; i++)
        {
            c.Children.Add(new Border { Width = 230, Height = 14, CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(Color.FromArgb(120, 10, 20, 50)) }.Pos(300, ys[i]));
            bars[i] = new Rectangle { Width = 1, Height = 14, RadiusX = 7, RadiusY = 7, Fill = new SolidColorBrush(WidgetUtil.Hex(i == 0 ? "#2E86FF" : i == 1 ? "#19C37D" : "#9B59FF")) };
            c.Children.Add(bars[i].Pos(300, ys[i]));
            vals[i] = WidgetUtil.Txt(c, 540, ys[i] - 3, "", 15, White, true, 120, TextAlignment.Right);
        }
        var cpu = live ? WidgetUtil.Counter("Processor", "% Processor Time", "_Total") : null;
        double totalRam = live ? TotalRamMb() : 0;
        var ramc = live ? WidgetUtil.Counter("Memory", "Available MBytes") : null;
        c.Unloaded += (_, _) => { cpu?.Dispose(); ramc?.Dispose(); };
        WidgetUtil.Live(c, 2, () =>
        {
            double cp = cpu?.NextValue() ?? 30;
            double rp = (ramc != null && totalRam > 0) ? (totalRam - ramc.NextValue()) / totalRam * 100 : 45;
            double dp = DiskPct();
            double[] p = { cp, rp, dp };
            for (int i = 0; i < 3; i++) { bars[i].Width = Math.Max(1, 230 * Math.Clamp(p[i], 0, 100) / 100); vals[i].Text = $"{labels[i]} {p[i]:N0}%"; }
        }, live);
    }

    // ===================== ניטור =====================
    private static void Cpu(Canvas c, bool live)
    {
        WidgetUtil.Txt(c, 230, 70, "CPU", 22, Dim, true, 200, TextAlignment.Center);
        var val = WidgetUtil.Txt(c, 230, 100, "--%", 56, White, true, 200, TextAlignment.Center);
        var temp = WidgetUtil.Txt(c, 560, 150, "", 20, WidgetUtil.Hex("#FFB36B"), true, 90, TextAlignment.Center);
        var cpu = live ? WidgetUtil.Counter("Processor", "% Processor Time", "_Total") : null;
        c.Unloaded += (_, _) => cpu?.Dispose();
        WidgetUtil.Live(c, 1.5, () =>
        {
            val.Text = $"{(cpu?.NextValue() ?? 23):N0}%";
            temp.Text = TryCpuTemp(out var t) ? $"{t:N0}°" : "";
        }, live);
    }

    private static void Ram(Canvas c, bool live) => RingWidget(c, live, 370, 95, "RAM", isRam: true);
    private static void Disk(Canvas c, bool live) => RingWidget(c, live, 340, 85, "C:", isRam: false);

    private static void RingWidget(Canvas c, bool live, double cx, double cy, string label, bool isRam)
    {
        double rad = 52, th = 14;
        c.Children.Add(new Ellipse { Width = rad * 2, Height = rad * 2, Stroke = new SolidColorBrush(Color.FromArgb(90, 120, 160, 220)), StrokeThickness = th }.Pos(cx - rad, cy - rad));
        var arc = new Microsoft.UI.Xaml.Shapes.Path { Stroke = new SolidColorBrush(WidgetUtil.Hex(isRam ? "#36C5FF" : "#21E6A5")), StrokeThickness = th, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        c.Children.Add(arc);
        var pct = WidgetUtil.Txt(c, cx - 50, cy - 16, "--%", 26, White, true, 100, TextAlignment.Center);
        var sub = WidgetUtil.Txt(c, cx - 60, cy + 16, "", 13, Dim, false, 120, TextAlignment.Center);
        var ramc = (live && isRam) ? WidgetUtil.Counter("Memory", "Available MBytes") : null;
        double totalRam = (live && isRam) ? TotalRamMb() : 0;
        c.Unloaded += (_, _) => ramc?.Dispose();
        WidgetUtil.Live(c, 2, () =>
        {
            double p; string s;
            if (isRam)
            {
                if (ramc != null && totalRam > 0) { double used = totalRam - ramc.NextValue(); p = used / totalRam * 100; s = $"{used / 1024:N1}/{totalRam / 1024:N1} GB"; }
                else { p = 45; s = ""; }
            }
            else
            {
                try { var d = new System.IO.DriveInfo("C:\\"); double tot = d.TotalSize, free = d.AvailableFreeSpace; p = (tot - free) / tot * 100; s = $"{free / 1e9:N0} GB פנוי"; }
                catch { p = 0; s = ""; }
            }
            pct.Text = $"{p:N0}%"; sub.Text = s;
            arc.Data = ArcGeometry(cx, cy, rad, Math.Clamp(p, 0, 99.9));
        }, live);
    }

    private static void Battery(Canvas c, bool live)
    {
        var pct = WidgetUtil.Txt(c, 60, 95, "--%", 46, White, true, 300, TextAlignment.Center);
        var state = WidgetUtil.Txt(c, 60, 160, "", 18, Dim, false, 300, TextAlignment.Center);
        WidgetUtil.Live(c, 10, () =>
        {
            try
            {
                var bs = Windows.System.Power.PowerManager.BatteryStatus;
                if (bs == Windows.System.Power.BatteryStatus.NotPresent) { pct.Text = "חשמל"; state.Text = "אין סוללה"; return; }
                pct.Text = Windows.System.Power.PowerManager.RemainingChargePercent + "%";
                state.Text = bs == Windows.System.Power.BatteryStatus.Charging ? "בטעינה" : "בשימוש";
            }
            catch { pct.Text = "--%"; }
        }, live);
    }

    private static void Network(Canvas c, bool live)
    {
        var down = WidgetUtil.Txt(c, 500, 85, "--", 22, WidgetUtil.Hex("#36C5FF"), true, 150, TextAlignment.Center);
        var up = WidgetUtil.Txt(c, 500, 155, "--", 22, WidgetUtil.Hex("#C58CFF"), true, 150, TextAlignment.Center);
        System.Diagnostics.PerformanceCounter[] recv = Array.Empty<System.Diagnostics.PerformanceCounter>();
        System.Diagnostics.PerformanceCounter[] sent = Array.Empty<System.Diagnostics.PerformanceCounter>();
        if (live)
        {
            try
            {
                var cat = new System.Diagnostics.PerformanceCounterCategory("Network Interface");
                var names = cat.GetInstanceNames().Where(n => !n.Contains("Loopback")).ToArray();
                recv = names.Select(n => { var x = new System.Diagnostics.PerformanceCounter("Network Interface", "Bytes Received/sec", n); x.NextValue(); return x; }).ToArray();
                sent = names.Select(n => { var x = new System.Diagnostics.PerformanceCounter("Network Interface", "Bytes Sent/sec", n); x.NextValue(); return x; }).ToArray();
            }
            catch { }
        }
        c.Unloaded += (_, _) => { foreach (var x in recv) x.Dispose(); foreach (var x in sent) x.Dispose(); };
        WidgetUtil.Live(c, 1.5, () =>
        {
            if (!live) { down.Text = "2.4 Mbps"; up.Text = "0.6 Mbps"; return; }
            double r = recv.Sum(x => { try { return x.NextValue(); } catch { return 0; } });
            double s = sent.Sum(x => { try { return x.NextValue(); } catch { return 0; } });
            down.Text = Rate(r); up.Text = Rate(s);
        }, live);
    }

    private static string Rate(double bytesPerSec)
    { double b = bytesPerSec * 8; return b >= 1e6 ? $"{b / 1e6:N1} Mbps" : $"{b / 1e3:N0} Kbps"; }

    // ===================== כלים =====================
    private static void Calculator(Canvas c, bool live)
    {
        var disp = WidgetUtil.Txt(c, 20, 55, "0", 34, White, true, 285, TextAlignment.Right);
        string expr = "";
        void Set(string s) { expr = s; disp.Text = s.Length == 0 ? "0" : s.Length > 14 ? s[^14..] : s; }
        string[,] keys = { { "7", "8", "9", "/" }, { "4", "5", "6", "*" }, { "1", "2", "3", "-" }, { "0", ".", "=", "+" } };
        double[] colx = { 55, 130, 205, 275 }; double[] rowy = { 150, 215, 280, 345 };
        for (int r = 0; r < 4; r++)
            for (int col = 0; col < 4; col++)
            {
                string k = keys[r, col];
                var b = HitButton(c, colx[col] - 32, rowy[r] - 30, 64, 58);
                b.Click += (_, _) =>
                {
                    if (k == "=") { try { Set(Eval(expr).ToString("G8")); } catch { Set("שגיאה"); expr = ""; } }
                    else { if (disp.Text == "שגיאה") expr = ""; Set(expr + k); }
                };
            }
    }

    private static void Converter(Canvas c, bool live)
    {
        c.Children.Add(new Border { Width = 320, Height = 210, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromArgb(205, 16, 24, 52)) }.Pos(130, 30));
        var cats = new (string name, (string u, double f)[] units)[]
        {
            ("אורך", new[]{("מ'",1.0),("ק\"מ",1000.0),("ס\"מ",0.01),("מייל",1609.34)}),
            ("משקל", new[]{("ק\"ג",1.0),("גרם",0.001),("טון",1000.0),("פאונד",0.453592)}),
        };
        var catBox = new ComboBox { Width = 300, FlowDirection = FlowDirection.RightToLeft };
        foreach (var k in cats) catBox.Items.Add(k.name); catBox.SelectedIndex = 0;
        var input = new TextBox { Width = 140, PlaceholderText = "ערך", FlowDirection = FlowDirection.RightToLeft };
        var from = new ComboBox { Width = 140 }; var to = new ComboBox { Width = 140 };
        var result = new TextBlock { Width = 300, FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(White), FlowDirection = FlowDirection.RightToLeft, TextAlignment = TextAlignment.Center };
        void FillUnits() { var u = cats[catBox.SelectedIndex].units; from.Items.Clear(); to.Items.Clear(); foreach (var x in u) { from.Items.Add(x.u); to.Items.Add(x.u); } from.SelectedIndex = 0; to.SelectedIndex = 1; }
        void Calc() { if (double.TryParse(input.Text, out var v) && from.SelectedIndex >= 0 && to.SelectedIndex >= 0) { var u = cats[catBox.SelectedIndex].units; result.Text = $"{v * u[from.SelectedIndex].f / u[to.SelectedIndex].f:G6}"; } }
        catBox.SelectionChanged += (_, _) => { FillUnits(); Calc(); };
        input.TextChanged += (_, _) => Calc(); from.SelectionChanged += (_, _) => Calc(); to.SelectionChanged += (_, _) => Calc();
        FillUnits();
        c.Children.Add(catBox.Pos(140, 40));
        c.Children.Add(from.Pos(140, 85)); c.Children.Add(to.Pos(295, 85));
        c.Children.Add(input.Pos(140, 135));
        c.Children.Add(result.Pos(140, 180));
    }

    private static void Folders(Canvas c, bool live)
    {
        // אייקון תיקייה → פתיחת מסמכים; שלוש שורות → מסמכים/תמונות/הורדות
        HitButton(c, 25, 55, 140, 130).Click += (_, _) => OpenPath(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        (string label, string path, double y)[] rows =
        {
            ("מסמכים", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), 60),
            ("תמונות", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), 118),
            ("הורדות", System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), 176),
        };
        foreach (var r in rows)
        {
            WidgetUtil.Txt(c, 220, r.y + 6, r.label, 18, White, true, 230, TextAlignment.Right);
            var hb = HitButton(c, 200, r.y - 6, 260, 46); var path = r.path; hb.Click += (_, _) => OpenPath(path);
        }
    }

    // ===================== מדיה =====================
    private static void Media(Canvas c, bool live)
    {
        var title = WidgetUtil.Txt(c, 230, 55, "אין מדיה מתנגנת", 22, White, true, 300, TextAlignment.Right);
        var artist = WidgetUtil.Txt(c, 230, 90, "", 16, Dim, false, 300, TextAlignment.Right);
        // פקדים: previous/play/next (לפי מיקומי הכפתורים המצוירים)
        HitButton(c, 430, 170, 56, 56).Click += (_, _) => MediaCmd(0);   // prev (right icon in RTL design ~ skip-back)
        HitButton(c, 500, 160, 76, 76).Click += (_, _) => MediaCmd(1);   // play/pause (center)
        HitButton(c, 590, 170, 56, 56).Click += (_, _) => MediaCmd(2);   // next
        WidgetUtil.Live(c, 3, async () =>
        {
            if (!live) { title.Text = "שם שיר"; artist.Text = "אמן"; return; }
            try
            {
                var mgr = await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var s = mgr.GetCurrentSession();
                if (s == null) { title.Text = "אין מדיה מתנגנת"; artist.Text = ""; return; }
                var props = await s.TryGetMediaPropertiesAsync();
                title.Text = string.IsNullOrWhiteSpace(props.Title) ? "אין מדיה מתנגנת" : props.Title;
                artist.Text = props.Artist ?? "";
            }
            catch { title.Text = "אין מדיה מתנגנת"; artist.Text = ""; }
        }, live);
    }

    private static async void MediaCmd(int cmd)
    {
        try
        {
            var mgr = await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = mgr.GetCurrentSession(); if (s == null) return;
            if (cmd == 0) await s.TrySkipPreviousAsync();
            else if (cmd == 1) await s.TryTogglePlayPauseAsync();
            else await s.TrySkipNextAsync();
        }
        catch { }
    }

    // ===================== helpers =====================
    private static WidgetInstance? CurrentInstance(Canvas c)
    {
        // מאתר את המופע לפי החלון המארח (דרך tag שמוצב ב-host). פשטני: לא נדרש כאן.
        return _buildingInstance;
    }
    [ThreadStatic] private static WidgetInstance? _buildingInstance;
    public static void SetBuildingInstance(WidgetInstance? i) => _buildingInstance = i;

    private static Button HitButton(Canvas c, double x, double y, double w, double h)
    {
        var b = new Button { Width = w, Height = h, Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0), Padding = new Thickness(0) };
        Canvas.SetLeft(b, x); Canvas.SetTop(b, y); c.Children.Add(b);
        return b;
    }

    private static Geometry ArcGeometry(double cx, double cy, double r, double pct)
    {
        double sweep = pct / 100.0 * 360.0;
        double a0 = -90 * Math.PI / 180, a1 = (-90 + sweep) * Math.PI / 180;
        var p0 = new Point(cx + r * Math.Cos(a0), cy + r * Math.Sin(a0));
        var p1 = new Point(cx + r * Math.Cos(a1), cy + r * Math.Sin(a1));
        var fig = new PathFigure { StartPoint = p0, IsClosed = false };
        fig.Segments.Add(new ArcSegment { Point = p1, Size = new Size(r, r), IsLargeArc = sweep > 180, SweepDirection = SweepDirection.Clockwise });
        var g = new PathGeometry(); g.Figures.Add(fig); return g;
    }

    private static double TotalRamMb()
    { try { using var s = new System.Management.ManagementObjectSearcher("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem"); foreach (System.Management.ManagementObject mo in s.Get()) return Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1024d; } catch { } return 0; }

    private static double DiskPct()
    { try { var d = new System.IO.DriveInfo("C:\\"); return (d.TotalSize - d.AvailableFreeSpace) / (double)d.TotalSize * 100; } catch { return 0; } }

    private static bool TryCpuTemp(out double t)
    {
        t = 0;
        try
        {
            using var s = new System.Management.ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            foreach (System.Management.ManagementObject mo in s.Get()) { t = (Convert.ToDouble(mo["CurrentTemperature"]) - 2732) / 10.0; return t > 0; }
        }
        catch { }
        return false;
    }

    private static double Eval(string expr)
    { var dt = new System.Data.DataTable(); return Convert.ToDouble(dt.Compute(expr, "")); }

    private static void OpenPath(string p) { try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch { } }
    private static void OpenApp(string uri) { try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { } }
    private static void OpenUri(string uri) { try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { } }
}

internal static class CanvasPosExt
{
    public static T Pos<T>(this T el, double x, double y) where T : UIElement
    { Canvas.SetLeft(el, x); Canvas.SetTop(el, y); return el; }
}
