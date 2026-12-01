using System;
using System.IO;
using System.Runtime.Versioning;
using WinX.Services;

namespace WinX.Helpers;

/// <summary>
/// חילוץ אייקון אמיתי של תוכנה מקובץ ה-EXE שלה ושמירתו כ-PNG במטמון.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class IconUtil
{
    public static string? GetAppIconPng(string exePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(exePath)) return null;
            var cacheDir = Path.Combine(SettingsService.Instance.DataDirectory, "IconCache");
            Directory.CreateDirectory(cacheDir);
            var key = Math.Abs(exePath.ToLowerInvariant().GetHashCode()).ToString();
            var outPath = Path.Combine(cacheDir, key + ".png");
            if (File.Exists(outPath)) return outPath;

            string? resolved = exePath;
            if (exePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                resolved = ResolveLnkTarget(exePath) ?? exePath;

            using var ico = System.Drawing.Icon.ExtractAssociatedIcon(resolved);
            if (ico == null) return null;
            using var bmp = ico.ToBitmap();
            bmp.Save(outPath, System.Drawing.Imaging.ImageFormat.Png);
            return outPath;
        }
        catch { return null; }
    }

    private static string? ResolveLnkTarget(string lnk)
    {
        // קריאת יעד קיצור דרך בצורה פשוטה (ללא COM) אינה תמיד אפשרית;
        // מחזירים null וכך ExtractAssociatedIcon יפעל על ה-lnk עצמו.
        return null;
    }
}
