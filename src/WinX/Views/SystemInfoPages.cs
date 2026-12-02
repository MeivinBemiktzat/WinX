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
    private System.Diagnostics.PerformanceCounter? _cpu, _ramAvail, _disk, _gpu;
    private System.Diagnostics.PerformanceCounter[] _net = Array.Empty<System.Diagnostics.PerformanceCounter>();
    private double _totalRamMb;

    private readonly Queue<double> _cpuHist = new();
    private Polyline _cpuLine = new();
    private readonly Canvas _cpuCanvas = new() { Height = 110 };
    private readonly TextBlock _cpuText = new() { FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Bold };

    private readonly ProgressBar _ramBar = new() { Maximum = 100, Height = 10 };
    private readonly TextBlock _ramText = new();
    private readonly ProgressBar _diskBar = new() { Maximum = 100, Height = 10 };
    private readonly TextBlock _diskText = new();
    private readonly ProgressBar _gpuBar = new() { Maximum = 100, Height = 10 };
    private readonly TextBlock _gpuText = new();
    private readonly TextBlock _netText = new() { FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };

    protected override void BuildContent(StackPanel root)
    {
        _cpuLine = new Polyline { Stroke = new SolidColorBrush(Color.FromArgb(255, 0, 120, 215)), StrokeThickness = 2 };
        _cpuCanvas.Children.Add(_cpuLine);
        _cpuCanvas.SizeChanged += (_, _) => Redraw();

        var cpuCard = new StackPanel { Spacing = 8 };
        cpuCard.Children.Add(_cpuText);
        cpuCard.Children.Add(_cpuCanvas);
        root.Children.Add(Ui.Card(cpuCard, "שימוש מעבד (%)"));

        root.Children.Add(Ui.Card(new StackPanel { Spacing = 6, Children = { _ramText, _ramBar } }, "זיכרון (RAM)"));
        root.Children.Add(Ui.Card(new StackPanel { Spacing = 6, Children = { _diskText, _diskBar } }, "דיסק (פעילות)"));
        root.Children.Add(Ui.Card(new StackPanel { Spacing = 6, Children = { _gpuText, _gpuBar } }, "כרטיס מסך (GPU)"));
        root.Children.Add(Ui.Card(new StackPanel { Spacing = 6, Children = { _netText } }, "רשת (תעבורה)"));

        InitCounters(root);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    private void InitCounters(StackPanel root)
    {
        try { _cpu = new("Processor", "% Processor Time", "_Total"); _cpu.NextValue(); } catch { }
        try
        {
            _ramAvail = new("Memory", "Available MBytes");
            _totalRamMb = GetTotalRamMb();
        }
        catch { }
        try { _disk = new("PhysicalDisk", "% Disk Time", "_Total"); _disk.NextValue(); } catch { }
        try
        {
            var cat = new System.Diagnostics.PerformanceCounterCategory("Network Interface");
            var names = cat.GetInstanceNames();
            var list = new System.Collections.Generic.List<System.Diagnostics.PerformanceCounter>();
            foreach (var n in names)
            {
                if (n.Contains("Loopback", StringComparison.OrdinalIgnoreCase)) continue;
                var c = new System.Diagnostics.PerformanceCounter("Network Interface", "Bytes Total/sec", n);
                c.NextValue(); list.Add(c);
            }
            _net = list.ToArray();
        }
        catch { }
        try
        {
            if (System.Diagnostics.PerformanceCounterCategory.Exists("GPU Engine"))
            {
                _gpu = new("GPU Engine", "Utilization Percentage", "_Total");
                _gpu.NextValue();
            }
        }
        catch { }

        if (_cpu == null && _ramAvail == null)
            root.Children.Add(Ui.Info("מוני ביצועים מוגבלים",
                "חלק ממוני הביצועים של Windows אינם זמינים במחשב זה.", InfoBarSeverity.Warning));
    }

    private static double GetTotalRamMb()
    {
        try
        {
            using var s = new System.Management.ManagementObjectSearcher("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem");
            foreach (System.Management.ManagementObject mo in s.Get())
                return Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1024d;
        }
        catch { }
        return 0;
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

            if (_ramAvail != null)
            {
                double avail = _ramAvail.NextValue();
                if (_totalRamMb > 0)
                {
                    double used = _totalRamMb - avail;
                    _ramBar.Value = Math.Clamp(used / _totalRamMb * 100, 0, 100);
                    _ramText.Text = $"{used / 1024:N1} / {_totalRamMb / 1024:N1} GB בשימוש ({_ramBar.Value:N0}%)";
                }
                else { _ramText.Text = $"{avail:N0} MB פנוי"; }
            }

            double disk = Math.Clamp(_disk?.NextValue() ?? 0, 0, 100);
            _diskBar.Value = disk; _diskText.Text = $"{disk:N0}% פעילות";

            double gpu = _gpu != null ? Math.Clamp(_gpu.NextValue(), 0, 100) : -1;
            if (gpu >= 0) { _gpuBar.Value = gpu; _gpuText.Text = $"{gpu:N0}% ניצול"; }
            else { _gpuBar.Value = 0; _gpuText.Text = "נתוני GPU אינם זמינים במחשב זה"; }

            double bytes = 0;
            foreach (var c in _net) { try { bytes += c.NextValue(); } catch { } }
            _netText.Text = FormatRate(bytes);
        }
        catch { }
    }

    private static string FormatRate(double bytesPerSec)
    {
        double bits = bytesPerSec * 8;
        if (bits >= 1_000_000) return $"{bits / 1_000_000:N1} Mbps";
        if (bits >= 1000) return $"{bits / 1000:N0} Kbps";
        return $"{bits:N0} bps";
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

    protected override void OnCleanup()
    {
        _timer?.Stop();
        _cpu?.Dispose(); _ramAvail?.Dispose(); _disk?.Dispose(); _gpu?.Dispose();
        foreach (var c in _net) c.Dispose();
    }
}
