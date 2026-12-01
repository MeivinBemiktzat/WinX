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
        MainWindow = new MainWindow();
        MainWindow.Activate();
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
