using System;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI;
using Windows.UI;
using WinX.Helpers;
using Path = System.IO.Path;

namespace WinX.Views;

// ==================== בוחן צבעים ====================
public sealed class ColorInspectorPage : ToolPage
{
    protected override string ToolId => "color";
    private DispatcherTimer? _timer;
    private readonly Rectangle _swatch = new() { Width = 120, Height = 120, RadiusX = 8, RadiusY = 8, Stroke = new SolidColorBrush(Colors.Gray), StrokeThickness = 1 };
    private readonly TextBlock _hex = new() { FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, IsTextSelectionEnabled = true };
    private readonly TextBlock _rgb = new() { IsTextSelectionEnabled = true };
    private readonly TextBlock _hsl = new() { IsTextSelectionEnabled = true };
    private readonly TextBlock _pos = new() { Opacity = 0.7 };
    private bool _frozen;
    private Color _current = Colors.Black;

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("דגימת צבע חיה",
            "הזז את העכבר על המסך. הצבע מתעדכן בזמן אמת. לחץ \"הקפא\" כדי לנעול ולהעתיק.",
            InfoBarSeverity.Informational));

        var freeze = new Button { Content = "הקפא / שחרר" };
        freeze.Click += (_, _) => _frozen = !_frozen;
        var copyHex = new Button { Content = "העתק HEX" };
        copyHex.Click += (_, _) => Ui.CopyToClipboard(_hex.Text);
        var copyRgb = new Button { Content = "העתק RGB" };
        copyRgb.Click += (_, _) => Ui.CopyToClipboard(_rgb.Text);

        var info = new StackPanel { Spacing = 6 };
        info.Children.Add(_hex); info.Children.Add(_rgb); info.Children.Add(_hsl); info.Children.Add(_pos);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _swatch.Margin = new Thickness(0, 0, 16, 0);
        Grid.SetColumn(_swatch, 0); Grid.SetColumn(info, 1);
        grid.Children.Add(_swatch); grid.Children.Add(info);

        var card = new StackPanel { Spacing = 12 };
        card.Children.Add(grid);
        card.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { freeze, copyHex, copyRgb } });
        root.Children.Add(Ui.Card(card, "צבע נוכחי"));

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _timer.Tick += (_, _) => Sample();
        _timer.Start();
    }

    private void Sample()
    {
        if (_frozen) return;
        try
        {
            Native.GetCursorPos(out var p);
            var hdc = Native.GetDC(IntPtr.Zero);
            uint c = Native.GetPixel(hdc, p.X, p.Y);
            Native.ReleaseDC(IntPtr.Zero, hdc);
            byte r = (byte)(c & 0xFF), g = (byte)((c >> 8) & 0xFF), b = (byte)((c >> 16) & 0xFF);
            _current = Color.FromArgb(255, r, g, b);
            _swatch.Fill = new SolidColorBrush(_current);
            _hex.Text = $"#{r:X2}{g:X2}{b:X2}";
            _rgb.Text = $"RGB({r}, {g}, {b})";
            var (h, s, l) = ToHsl(r, g, b);
            _hsl.Text = $"HSL({h:N0}°, {s:N0}%, {l:N0}%)";
            _pos.Text = $"מיקום: {p.X}, {p.Y}";
        }
        catch { }
    }

    private static (double, double, double) ToHsl(byte r, byte g, byte b)
    {
        double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
        double max = Math.Max(rf, Math.Max(gf, bf)), min = Math.Min(rf, Math.Min(gf, bf));
        double h = 0, s, l = (max + min) / 2;
        double d = max - min;
        if (d == 0) { s = 0; }
        else
        {
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (max == rf) h = (gf - bf) / d + (gf < bf ? 6 : 0);
            else if (max == gf) h = (bf - rf) / d + 2;
            else h = (rf - gf) / d + 4;
            h *= 60;
        }
        return (h, s * 100, l * 100);
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    { base.OnNavigatedFrom(e); _timer?.Stop(); }
}

// ==================== סרגל מסך ====================
public sealed class ScreenRulerPage : ToolPage
{
    protected override string ToolId => "ruler";
    private DispatcherTimer? _timer;
    private readonly TextBlock _cur = new() { FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock _a = new() { Opacity = 0.8 };
    private readonly TextBlock _b = new() { Opacity = 0.8 };
    private readonly TextBlock _dist = new() { FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private Native.POINT _pa, _pb;
    private bool _hasA, _hasB;

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("מדידת מרחקים",
            "הזז את העכבר לנקודה הרצויה ולחץ \"סמן נקודה A/B\". המרחק מחושב בפיקסלים.",
            InfoBarSeverity.Informational));
        var setA = new Button { Content = "סמן נקודה A" };
        setA.Click += (_, _) => { Native.GetCursorPos(out _pa); _hasA = true; Update(); };
        var setB = new Button { Content = "סמן נקודה B" };
        setB.Click += (_, _) => { Native.GetCursorPos(out _pb); _hasB = true; Update(); };

        var card = new StackPanel { Spacing = 8 };
        card.Children.Add(_cur);
        card.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { setA, setB } });
        card.Children.Add(_a); card.Children.Add(_b); card.Children.Add(_dist);
        root.Children.Add(Ui.Card(card, "סרגל"));

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += (_, _) => { Native.GetCursorPos(out var p); _cur.Text = $"מיקום נוכחי: {p.X}, {p.Y}"; };
        _timer.Start();
    }

    private void Update()
    {
        if (_hasA) _a.Text = $"נקודה A: {_pa.X}, {_pa.Y}";
        if (_hasB) _b.Text = $"נקודה B: {_pb.X}, {_pb.Y}";
        if (_hasA && _hasB)
        {
            int dx = _pb.X - _pa.X, dy = _pb.Y - _pa.Y;
            double d = Math.Sqrt(dx * dx + dy * dy);
            _dist.Text = $"מרחק: {d:N1} px · אופקי {Math.Abs(dx)} px · אנכי {Math.Abs(dy)} px";
        }
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    { base.OnNavigatedFrom(e); _timer?.Stop(); }
}

// ==================== צילום מסך ====================
public sealed class ScreenCapturePage : ToolPage
{
    protected override string ToolId => "capture";
    private readonly Image _preview = new() { MaxHeight = 360, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right };
    private string? _lastPath;

    protected override void BuildContent(StackPanel root)
    {
        var shot = new Button { Content = "צלם מסך מלא" };
        shot.Click += async (_, _) => await Capture();
        var save = new Button { Content = "שמור כקובץ..." };
        save.Click += async (_, _) => await Save();
        var open = new Button { Content = "פתח תיקיית תמונות" };
        open.Click += (_, _) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        { FileName = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), UseShellExecute = true });

        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { shot, save, open } });
        root.Children.Add(Ui.Card(_preview, "תצוגה מקדימה"));
    }

    private async System.Threading.Tasks.Task Capture()
    {
        try
        {
            var dir = Path.Combine(Services.SettingsService.Instance.DataDirectory, "Screenshots");
            Directory.CreateDirectory(dir);
            _lastPath = Path.Combine(dir, $"WinX-{DateTime.Now:yyyyMMdd-HHmmss}.png");
            ScreenCaptureHelper.CaptureVirtualScreen(_lastPath);
            var bmp = new BitmapImage();
            using var fs = File.OpenRead(_lastPath);
            await bmp.SetSourceAsync(fs.AsRandomAccessStream());
            _preview.Source = bmp;
        }
        catch (Exception ex)
        {
            await new ContentDialog { Title = "שגיאה בצילום", Content = ex.Message, CloseButtonText = "סגור", XamlRoot = this.XamlRoot }.ShowAsync();
        }
    }

    private async System.Threading.Tasks.Task Save()
    {
        if (_lastPath == null) { await Capture(); }
        if (_lastPath == null) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{_lastPath}\"") { UseShellExecute = true });
    }
}

// ==================== זכוכית מגדלת ====================
public sealed class MagnifierPage : ToolPage
{
    protected override string ToolId => "magnifier";
    private DispatcherTimer? _timer;
    private readonly Image _view = new() { Width = 420, Height = 300 };
    private int _zoom = 4;

    protected override void BuildContent(StackPanel root)
    {
        var slider = new Slider { Minimum = 2, Maximum = 10, Value = 4, Width = 240, Header = "מידת הגדלה" };
        slider.ValueChanged += (_, e) => _zoom = (int)e.NewValue;
        root.Children.Add(slider);
        root.Children.Add(Ui.Card(_view, "אזור סביב הסמן"));

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        _timer.Tick += async (_, _) => await Update();
        _timer.Start();
    }

    private async System.Threading.Tasks.Task Update()
    {
        try
        {
            Native.GetCursorPos(out var p);
            int size = 420 / _zoom;
            using var ms = ScreenCaptureHelper.CaptureRegionToPng(p.X - size / 2, p.Y - size / 2, size, (int)(size * 300.0 / 420));
            if (ms == null) return;
            var bmp = new BitmapImage();
            await bmp.SetSourceAsync(ms.AsRandomAccessStream());
            _view.Source = bmp;
        }
        catch { }
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    { base.OnNavigatedFrom(e); _timer?.Stop(); }
}
