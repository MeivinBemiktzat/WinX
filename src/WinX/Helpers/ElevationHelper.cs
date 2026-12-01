using System;
using System.Diagnostics;
using System.Security.Principal;

namespace WinX.Helpers;

internal static class ElevationHelper
{
    public static bool IsElevated
    {
        get
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                var p = new WindowsPrincipal(id);
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    /// <summary>מפעיל מחדש את WinX עם הרשאות מנהל.</summary>
    public static bool RelaunchAsAdmin()
    {
        try
        {
            var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(exe)) return false;
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
            return true;
        }
        catch { return false; }
    }

    /// <summary>מריץ פקודה מורמת (עם בקשת UAC) ומחזיר האם הופעלה.</summary>
    public static bool RunElevated(string fileName, string arguments)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas"
            });
            return true;
        }
        catch { return false; }
    }
}
