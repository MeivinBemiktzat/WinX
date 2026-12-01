using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WinX.Models;

namespace WinX.Services;

/// <summary>
/// מנהל ערכת הנושא וחומר הרקע (Mica / Acrylic) של החלון הראשי.
/// </summary>
public sealed class ThemeService
{
    private static readonly Lazy<ThemeService> _instance = new(() => new ThemeService());
    public static ThemeService Instance => _instance.Value;

    private Window? _window;

    public void Attach(Window window) => _window = window;

    public void Apply()
    {
        if (_window == null) return;
        ApplyTheme();
        ApplyBackdrop();
    }

    public void ApplyTheme()
    {
        if (_window?.Content is not FrameworkElement root) return;
        var theme = SettingsService.Instance.Settings.Theme switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
        root.RequestedTheme = theme;
    }

    public void ApplyBackdrop()
    {
        if (_window == null) return;
        try
        {
            _window.SystemBackdrop = SettingsService.Instance.Settings.BackdropMaterial switch
            {
                "Mica" => new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.Base },
                "MicaAlt" => new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt },
                "Acrylic" => new DesktopAcrylicBackdrop(),
                _ => null
            };
        }
        catch
        {
            // Mica אינו נתמך בכל גרסאות Windows 10 — נשאר ללא חומר רקע.
        }
    }
}
