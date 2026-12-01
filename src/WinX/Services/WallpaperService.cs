using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WinX.Services;

/// <summary>
/// שינוי טפט שולחן העבודה וצבע ההדגשה של המערכת (הפיך).
/// </summary>
public static class WallpaperService
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

    private const int SPI_SETDESKWALLPAPER = 0x0014;
    private const int SPIF_UPDATEINIFILE = 0x01;
    private const int SPIF_SENDCHANGE = 0x02;

    public static string? GetCurrentWallpaper()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
            return k?.GetValue("WallPaper")?.ToString();
        }
        catch { return null; }
    }

    public static bool SetWallpaper(string path, string style = "fill")
    {
        try
        {
            if (!File.Exists(path)) return false;
            // style: fill=10, fit=6, stretch=2, tile=0, center=0, span=22
            using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
            {
                var (ws, tile) = style switch
                {
                    "fit" => ("6", "0"),
                    "stretch" => ("2", "0"),
                    "tile" => ("0", "1"),
                    "center" => ("0", "0"),
                    "span" => ("22", "0"),
                    _ => ("10", "0")
                };
                k?.SetValue("WallpaperStyle", ws);
                k?.SetValue("TileWallpaper", tile);
            }
            SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, path, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            Log.Action("Wallpaper", $"set {Path.GetFileName(path)} ({style})");
            return true;
        }
        catch (Exception ex) { Log.Error("Wallpaper", ex); return false; }
    }

    // ===== צבע הדגשה =====
    public static string? GetAccentColorHex()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (k?.GetValue("AccentColor") is int abgr)
            {
                byte r = (byte)(abgr & 0xFF), g = (byte)((abgr >> 8) & 0xFF), b = (byte)((abgr >> 16) & 0xFF);
                return $"#{r:X2}{g:X2}{b:X2}";
            }
        }
        catch { }
        return null;
    }
}
