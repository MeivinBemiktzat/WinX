using System;
using System.Runtime.InteropServices;

namespace WinX.Helpers;

/// <summary>
/// שילוב חלונות ווידג'ט בשכבת שולחן העבודה (מתחת לחלונות רגילים), עם ניסיון
/// לעגן מאחורי אייקוני שולחן העבודה (WorkerW) כמו Rainmeter, וחלופה בטוחה.
/// </summary>
internal static class DesktopLayer
{
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr FindWindow(string? cls, string? win);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr child, string? cls, string? win);
    [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr child, IntPtr newParent);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Native.EnumWindowsProc cb, IntPtr p);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    /// <summary>שכבת שולחן עבודה בטוחה: ללא גניבת פוקוס, מתחת לחלונות רגילים.</summary>
    public static void SendToDesktop(IntPtr hwnd)
    {
        try
        {
            int ex = Native.GetWindowLong(hwnd, GWL_EXSTYLE);
            Native.SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
            // HWND_BOTTOM
            Native.SetWindowPos(hwnd, new IntPtr(1), 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }
        catch { }
    }

    /// <summary>ניסיון לעגן מאחורי אייקוני שולחן העבודה (WorkerW). מחזיר האם הצליח.</summary>
    public static bool TryEmbedBehindIcons(IntPtr hwnd)
    {
        try
        {
            var progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return false;
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);

            IntPtr workerw = IntPtr.Zero;
            EnumWindows((top, _) =>
            {
                var shell = FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (shell != IntPtr.Zero)
                    workerw = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
                return true;
            }, IntPtr.Zero);

            if (workerw == IntPtr.Zero) return false;
            return SetParent(hwnd, workerw) != IntPtr.Zero;
        }
        catch { return false; }
    }
}
