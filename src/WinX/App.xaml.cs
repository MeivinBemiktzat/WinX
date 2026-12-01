using System;
using Microsoft.UI.Xaml;
using WinX.Services;

namespace WinX;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public App()
    {
        this.InitializeComponent();
        this.UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        SettingsService.Instance.Load();
        Log.Info("App", "launched");

        // מצב הרצת סביבת עבודה ישירה (מקיצור דרך בשולחן העבודה / מגש).
        var cmd = Environment.GetCommandLineArgs();
        int idx = Array.FindIndex(cmd, a => a.Equals("--run-workspace", StringComparison.OrdinalIgnoreCase));
        if (idx >= 0 && idx + 1 < cmd.Length)
        {
            RunWorkspaceAndExit(cmd[idx + 1]);
            return;
        }

        MainWindow = new MainWindow();
        MainWindow.Activate();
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
        // רישום בסיסי של חריגות לקובץ לוג, כדי שלא ניפול בשקט.
        try
        {
            var dir = SettingsService.Instance.RootDirectory;
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(dir, "error.log"),
                $"[{DateTime.Now:u}] {e.Message}\n{e.Exception}\n\n");
        }
        catch { }
        e.Handled = true;
    }
}
