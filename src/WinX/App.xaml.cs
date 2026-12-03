using System;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Services;

namespace WinX;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public App()
    {
        Boot.Log("App ctor");
        this.InitializeComponent();
        this.UnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Boot.Log("AppDomain unhandled: " + (e.ExceptionObject as Exception)?.ToString());
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) =>
        { Boot.Log("Unobserved task: " + e.Exception); e.SetObserved(); };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Boot.Log("OnLaunched begin");
        try { SettingsService.Instance.Load(); Boot.Log("settings loaded"); }
        catch (Exception ex) { Boot.Log("settings load FAILED: " + ex); }

        try { Log.Info("App", "launched"); } catch { }

        // מצב הרצת סביבת עבודה ישירה (מקיצור דרך בשולחן העבודה / מגש).
        try
        {
            var cmd = Environment.GetCommandLineArgs();
            int idx = Array.FindIndex(cmd, a => a.Equals("--run-workspace", StringComparison.OrdinalIgnoreCase));
            if (idx >= 0 && idx + 1 < cmd.Length) { RunWorkspaceAndExit(cmd[idx + 1]); return; }
        }
        catch (Exception ex) { Boot.Log("cmd parse failed: " + ex); }

        // יצירת החלון הראשי — חייב להצליח ולהיפתח גם אם שירות משני נכשל.
        try
        {
            MainWindow = new MainWindow();
            Boot.Log("MainWindow constructed");
            MainWindow.Activate();
            Boot.Log("MainWindow activated");
        }
        catch (Exception ex)
        {
            Boot.Log("MainWindow FAILED: " + ex);
            ShowFallbackWindow(ex);
        }
    }

    /// <summary>חלון מינימלי שמוצג אם יצירת החלון הראשי נכשלה — כדי שלעולם
    /// לא ניסגר בשקט (Exit Code 0 ללא חלון).</summary>
    private void ShowFallbackWindow(Exception ex)
    {
        try
        {
            var w = new Window { Title = "WinX" };
            var panel = new StackPanel { Padding = new Thickness(24), Spacing = 10 };
            panel.Children.Add(new TextBlock { Text = "אירעה שגיאה בהפעלת WinX", FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            panel.Children.Add(new TextBlock { Text = "פרטי השגיאה נשמרו ב-startup.log בתיקיית הנתונים.", Opacity = 0.8 });
            panel.Children.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12 });
            var open = new Button { Content = "פתח תיקיית נתונים" };
            open.Click += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Boot.Dir) { UseShellExecute = true }); } catch { } };
            panel.Children.Add(open);
            w.Content = new Grid { FlowDirection = FlowDirection.RightToLeft, Children = { panel } };
            MainWindow = w;
            w.Activate();
            Boot.Log("fallback window shown");
        }
        catch (Exception e2) { Boot.Log("fallback FAILED: " + e2); }
    }

    private void RunWorkspaceAndExit(string id)
    {
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        var ws = Services.WorkspaceService.Instance.ById(id);
        if (ws == null) { Exit(); return; }
        System.Threading.Tasks.Task.Run(async () =>
        {
            try { await Services.WorkspaceService.Instance.LaunchAsync(ws); }
            catch (Exception ex) { Log.Error("App", ex); }
            dispatcher?.TryEnqueue(() => Exit());
        });
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Boot.Log("XAML unhandled: " + e.Message + "\n" + e.Exception);
        try
        {
            File.AppendAllText(Path.Combine(Boot.Dir, "error.log"),
                $"[{DateTime.Now:u}] {e.Message}\n{e.Exception}\n\n");
        }
        catch { }
        e.Handled = true;
    }
}

/// <summary>רישום אתחול עצמאי לחלוטין — אינו תלוי בשום שירות אחר.</summary>
internal static class Boot
{
    public static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinX");

    public static void Log(string msg)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.AppendAllText(Path.Combine(Dir, "startup.log"), $"[{DateTime.Now:HH:mm:ss.fff}] {msg}{Environment.NewLine}");
        }
        catch { }
    }
}
