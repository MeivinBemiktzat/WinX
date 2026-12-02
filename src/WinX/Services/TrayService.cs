using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace WinX.Services;

/// <summary>
/// מגש מערכת (System Tray) באמצעות Shell_NotifyIcon. מאפשר הפעלת סביבות
/// עבודה ושחזור החלון גם כשהחלון הראשי סגור/ממוזער.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class TrayService
{
    private static readonly Lazy<TrayService> _inst = new(() => new TrayService());
    public static TrayService Instance => _inst.Value;

    public const uint CallbackMessage = 0x0400 + 100; // WM_USER+100

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(int msg, ref NOTIFYICONDATA data);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(IntPtr hMenu, uint flags, uint id, string? item);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr hMenu);
    [DllImport("user32.dll")] private static extern int TrackPopupMenuEx(IntPtr hMenu, uint flags, int x, int y, IntPtr hWnd, IntPtr lptpm);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

    private const int NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
    private const int NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4;
    private const uint MF_STRING = 0x0, MF_SEPARATOR = 0x800;
    private const uint TPM_RETURNCMD = 0x100, TPM_RIGHTBUTTON = 0x2;
    private const uint WM_RBUTTONUP = 0x0205, WM_LBUTTONDBLCLK = 0x0203;

    private const uint CMD_OPEN = 1, CMD_EXIT = 2, CMD_FEED = 3, CMD_WS_BASE = 1000;

    private IntPtr _hwnd;
    private bool _added;

    public Action? OnOpenRequested;
    public Action? OnExitRequested;
    public Action? OnFeedRequested;

    public void Attach(IntPtr hwnd)
    {
        _hwnd = hwnd;
        try
        {
            var data = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = hwnd,
                uID = 1,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = (int)CallbackMessage,
                hIcon = LoadAppIcon(),
                szTip = "WinX — מרכז הכלים"
            };
            _added = Shell_NotifyIcon(NIM_ADD, ref data);
            Log.Info("Tray", _added ? "icon added" : "icon add failed");
        }
        catch (Exception ex) { Log.Error("Tray", ex); }
    }

    public void Remove()
    {
        if (!_added) return;
        var data = new NOTIFYICONDATA { cbSize = Marshal.SizeOf<NOTIFYICONDATA>(), hWnd = _hwnd, uID = 1 };
        try { Shell_NotifyIcon(NIM_DELETE, ref data); } catch { }
        _added = false;
    }

    private static IntPtr LoadAppIcon()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe))
            {
                var ico = System.Drawing.Icon.ExtractAssociatedIcon(exe);
                if (ico != null) return ico.Handle;
            }
        }
        catch { }
        return IntPtr.Zero;
    }

    /// <summary>נקרא מתוך ה-WndProc של החלון הראשי עבור הודעות המגש.</summary>
    public void OnTrayMessage(IntPtr wParam, IntPtr lParam)
    {
        uint ev = (uint)(lParam.ToInt64() & 0xFFFF);
        if (ev == WM_LBUTTONDBLCLK) { OnOpenRequested?.Invoke(); return; }
        if (ev == WM_RBUTTONUP) ShowMenu();
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        try
        {
            AppendMenu(menu, MF_STRING, CMD_OPEN, "פתח את WinX");
            if (FeedService.Instance.Settings.TrayFeedEnabled)
                AppendMenu(menu, MF_STRING, CMD_FEED, "עדכונים אחרונים");
            AppendMenu(menu, MF_SEPARATOR, 0, null);

            var workspaces = WorkspaceService.Instance.Workspaces;
            for (int i = 0; i < workspaces.Count && i < 40; i++)
                AppendMenu(menu, MF_STRING, CMD_WS_BASE + (uint)i, "הפעל: " + workspaces[i].Name);

            if (workspaces.Count > 0) AppendMenu(menu, MF_SEPARATOR, 0, null);
            AppendMenu(menu, MF_STRING, CMD_EXIT, "יציאה");

            GetCursorPos(out var p);
            SetForegroundWindow(_hwnd);
            int cmd = TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON, p.X, p.Y, _hwnd, IntPtr.Zero);
            HandleCommand((uint)cmd);
        }
        catch (Exception ex) { Log.Error("Tray", ex); }
        finally { DestroyMenu(menu); }
    }

    private void HandleCommand(uint cmd)
    {
        if (cmd == 0) return;
        if (cmd == CMD_OPEN) { OnOpenRequested?.Invoke(); return; }
        if (cmd == CMD_FEED) { OnFeedRequested?.Invoke(); return; }
        if (cmd == CMD_EXIT) { Remove(); OnExitRequested?.Invoke(); return; }
        if (cmd >= CMD_WS_BASE)
        {
            int idx = (int)(cmd - CMD_WS_BASE);
            var list = WorkspaceService.Instance.Workspaces;
            if (idx >= 0 && idx < list.Count)
                _ = WorkspaceService.Instance.LaunchAsync(list[idx]);
        }
    }
}
