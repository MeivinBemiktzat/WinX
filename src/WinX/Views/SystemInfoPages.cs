using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using WinX.Helpers;

namespace WinX.Views;

// ==================== מידע מערכת וחומרה ====================
public sealed class SystemInfoPage : ToolPage
{
    protected override string ToolId => "sysinfo";

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Section("מערכת הפעלה", new()
        {
            ("שם מחשב", Environment.MachineName),
            ("משתמש", Environment.UserName),
            ("גרסת Windows", Environment.OSVersion.VersionString),
            ("ארכיטקטורה", System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString()),
            ("זמן פעילות", TimeSpan.FromMilliseconds(Environment.TickCount64).ToString(@"d\.hh\:mm\:ss")),
        }));

        root.Children.Add(Section("מעבד", Cpu()));
        root.Children.Add(Section("זיכרון", Memory()));
        root.Children.Add(Section("כרטיס מסך", Gpu()));
        root.Children.Add(Section("דיסקים", Disks()));
    }

    private Border Section(string title, List<(string, string)> rows)
    {
        var sp = new StackPanel { Spacing = 6 };
        foreach (var (k, v) in rows)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var kt = new TextBlock { Text = k, Opacity = 0.7 };
            var vt = new TextBlock { Text = v, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
            Grid.SetColumn(kt, 0); Grid.SetColumn(vt, 1);
            g.Children.Add(kt); g.Children.Add(vt);
            sp.Children.Add(g);
        }
        return Ui.Card(sp, title);
    }

    private List<(string, string)> Cpu()
    {
        var rows = new List<(string, string)> { ("ליבות לוגיות", Environment.ProcessorCount.ToString()) };
        try
        {
            using var s = new ManagementObjectSearcher("SELECT Name, MaxClockSpeed, NumberOfCores FROM Win32_Processor");
            foreach (ManagementObject mo in s.Get())
            {
                rows.Insert(0, ("דגם", mo["Name"]?.ToString()?.Trim() ?? "—"));
                rows.Add(("ליבות פיזיות", mo["NumberOfCores"]?.ToString() ?? "—"));
                rows.Add(("תדר מרבי", (mo["MaxClockSpeed"] ?? "—") + " MHz"));
            }
        }
        catch { }
        return rows;
    }

    private List<(string, string)> Memory()
    {
        var rows = new List<(string, string)>();
        try
        {
            using var s = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
            foreach (ManagementObject mo in s.Get())
            {
                double total = Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1024d / 1024d;
                double free = Convert.ToDouble(mo["FreePhysicalMemory"]) / 1024d / 1024d;
                rows.Add(("סך הכול", $"{total:N1} GB"));
                rows.Add(("פנוי", $"{free:N1} GB"));
                rows.Add(("בשימוש", $"{total - free:N1} GB"));
            }
        }
        catch { }
        return rows;
    }

    private List<(string, string)> Gpu()
    {
        var rows = new List<(string, string)>();
        try
        {
            using var s = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            foreach (ManagementObject mo in s.Get())
            {
                rows.Add(("דגם", mo["Name"]?.ToString() ?? "—"));
                if (mo["AdapterRAM"] != null && long.TryParse(mo["AdapterRAM"].ToString(), out var ram) && ram > 0)
                    rows.Add(("זיכרון", $"{ram / 1024d / 1024d / 1024d:N1} GB"));
            }
        }
        catch { }
        if (rows.Count == 0) rows.Add(("—", "לא נמצא מידע"));
        return rows;
    }

    private List<(string, string)> Disks()
    {
        var rows = new List<(string, string)>();
        foreach (var d in System.IO.DriveInfo.GetDrives().Where(d => d.IsReady))
        {
            try
            {
                double total = d.TotalSize / 1024d / 1024d / 1024d;
                double free = d.AvailableFreeSpace / 1024d / 1024d / 1024d;
                rows.Add(($"כונן {d.Name}", $"{free:N0} GB פנוי מתוך {total:N0} GB ({d.DriveFormat})"));
            }
            catch { }
        }
        return rows;
    }
}

// ==================== ניטור ביצועים ====================
public sealed class PerfMonitorPage : ToolPage
{
    protected override string ToolId => "perf";
    private DispatcherTimer? _timer;
    private System.Diagnostics.PerformanceCounter? _cpu;
    private System.Diagnostics.PerformanceCounter? _ram;
    private readonly Queue<double> _cpuHist = new();
    private Polyline _cpuLine = new();
    private Canvas _cpuCanvas = new() { Height = 120 };
    private TextBlock _cpuText = new() { FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Bold };
    private ProgressBar _ramBar = new() { Maximum = 100, Height = 10 };
    private TextBlock _ramText = new();

    protected override void BuildContent(StackPanel root)
    {
        _cpuLine = new Polyline { Stroke = new SolidColorBrush(Color.FromArgb(255, 0, 120, 215)), StrokeThickness = 2 };
        _cpuCanvas.Children.Add(_cpuLine);
        _cpuCanvas.SizeChanged += (_, _) => Redraw();

        var cpuCard = new StackPanel { Spacing = 8 };
        cpuCard.Children.Add(_cpuText);
        cpuCard.Children.Add(_cpuCanvas);
        root.Children.Add(Ui.Card(cpuCard, "שימוש מעבד (%)"));

        var ramCard = new StackPanel { Spacing = 8 };
        ramCard.Children.Add(_ramText);
        ramCard.Children.Add(_ramBar);
        root.Children.Add(Ui.Card(ramCard, "זיכרון זמין"));

        try
        {
            _cpu = new System.Diagnostics.PerformanceCounter("Processor", "% Processor Time", "_Total");
            _ram = new System.Diagnostics.PerformanceCounter("Memory", "Available MBytes");
            _cpu.NextValue();
        }
        catch
        {
            root.Children.Add(Ui.Info("מוני ביצועים לא זמינים",
                "לא ניתן לקרוא ממוני הביצועים של Windows במחשב זה.", InfoBarSeverity.Warning));
        }

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    private void Tick()
    {
        try
        {
            double cpu = _cpu?.NextValue() ?? 0;
            _cpuText.Text = $"{cpu:N0}%";
            _cpuHist.Enqueue(cpu);
            while (_cpuHist.Count > 60) _cpuHist.Dequeue();
            Redraw();

            double availMb = _ram?.NextValue() ?? 0;
            _ramText.Text = $"{availMb:N0} MB פנוי";
            _ramBar.Value = Math.Min(100, availMb / 160.0);
        }
        catch { }
    }

    private void Redraw()
    {
        if (_cpuCanvas.ActualWidth <= 0) return;
        var pts = new PointCollection();
        var data = _cpuHist.ToArray();
        double w = _cpuCanvas.ActualWidth, h = _cpuCanvas.Height;
        for (int i = 0; i < data.Length; i++)
        {
            double x = data.Length <= 1 ? 0 : w * i / (data.Length - 1);
            double y = h - (data[i] / 100.0 * h);
            pts.Add(new Windows.Foundation.Point(x, y));
        }
        _cpuLine.Points = pts;
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _timer?.Stop();
        _cpu?.Dispose(); _ram?.Dispose();
    }
}
