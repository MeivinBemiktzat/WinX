using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WinX.Models;

namespace WinX.Services;

/// <summary>
/// קיצורי מקלדת גלובליים להפעלת סביבות עבודה (RegisterHotKey).
/// פועל רק כאשר WinX פתוח. מוגן לחלוטין — כשל ברישום לא יפיל את התוכנה.
/// </summary>
public sealed class HotkeyService
{
    private static readonly Lazy<HotkeyService> _inst = new(() => new HotkeyService());
    public static HotkeyService Instance => _inst.Value;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")] private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const int GWLP_WNDPROC = -4;
    private const uint WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8;

    private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private IntPtr _hwnd;
    private IntPtr _prevProc;
    private WndProc? _proc; // חובה לשמור הפניה כדי שלא ייאסף ע"י ה-GC
    private readonly Dictionary<int, string> _idToWorkspace = new();
    private int _nextId = 0xB000;
    private bool _attached;

    public void Attach(IntPtr hwnd)
    {
        if (_attached) return;
        _hwnd = hwnd;
        try
        {
            _proc = HookProc;
            _prevProc = SetWindowLongPtr(_hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(_proc));
            _attached = true;
        }
        catch (Exception ex) { Log.Error("Hotkeys", ex); }
    }

    private IntPtr HookProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == TrayService.CallbackMessage)
        {
            try { TrayService.Instance.OnTrayMessage(wParam, lParam); } catch (Exception ex) { Log.Error("Tray", ex); }
        }
        if (msg == WM_HOTKEY && _idToWorkspace.TryGetValue(wParam.ToInt32(), out var wsId))
        {
            try
            {
                var ws = WorkspaceService.Instance.ById(wsId);
                if (ws != null) _ = WorkspaceService.Instance.LaunchAsync(ws);
            }
            catch (Exception ex) { Log.Error("Hotkeys", ex); }
        }
        return CallWindowProc(_prevProc, hWnd, msg, wParam, lParam);
    }

    /// <summary>רושם מחדש את כל קיצורי המקלדת של הסביבות.</summary>
    public void Reload()
    {
        if (!_attached) return;
        foreach (var id in new List<int>(_idToWorkspace.Keys))
            try { UnregisterHotKey(_hwnd, id); } catch { }
        _idToWorkspace.Clear();

        foreach (var w in WorkspaceService.Instance.Workspaces)
        {
            if (string.IsNullOrWhiteSpace(w.Hotkey)) continue;
            if (!TryParse(w.Hotkey, out var mods, out var vk)) continue;
            int id = _nextId++;
            try
            {
                if (RegisterHotKey(_hwnd, id, mods, vk))
                {
                    _idToWorkspace[id] = w.Id;
                    Log.Info("Hotkeys", $"registered {w.Hotkey} -> {w.Name}");
                }
            }
            catch (Exception ex) { Log.Error("Hotkeys", ex); }
        }
    }

    private static bool TryParse(string s, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        var parts = s.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var p in parts)
        {
            switch (p.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= MOD_CONTROL; break;
                case "alt": mods |= MOD_ALT; break;
                case "shift": mods |= MOD_SHIFT; break;
                case "win": case "windows": mods |= MOD_WIN; break;
                default:
                    if (p.Length == 1 && char.IsLetterOrDigit(p[0])) vk = char.ToUpperInvariant(p[0]);
                    else if (p.StartsWith("F", StringComparison.OrdinalIgnoreCase) && int.TryParse(p[1..], out var fn) && fn is >= 1 and <= 12)
                        vk = (uint)(0x70 + fn - 1);
                    break;
            }
        }
        return vk != 0 && mods != 0;
    }
}
