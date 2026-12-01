using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WinX.Services;

/// <summary>
/// מערכת Logging מרכזית: רושמת פעולות, לחיצות ושגיאות לקובץ מקומי,
/// עם מאגר בזיכרון לצפייה בתוך התוכנה (היסטוריית פעולות).
/// </summary>
public static class Log
{
    public enum Level { Info, Action, Warn, Error }

    public sealed record Entry(DateTime Time, Level Level, string Source, string Message);

    private static readonly ConcurrentQueue<Entry> _recent = new();
    private static readonly object _fileLock = new();
    private const int MaxRecent = 500;

    public static string LogFile =>
        Path.Combine(SettingsService.Instance.RootDirectory, "winx.log");

    public static event EventHandler<Entry>? Logged;

    public static void Info(string source, string msg) => Write(Level.Info, source, msg);
    public static void Action(string source, string msg) => Write(Level.Action, source, msg);
    public static void Warn(string source, string msg) => Write(Level.Warn, source, msg);
    public static void Error(string source, string msg) => Write(Level.Error, source, msg);
    public static void Error(string source, Exception ex) => Write(Level.Error, source, ex.Message + "\n" + ex);

    public static void Write(Level level, string source, string msg)
    {
        var e = new Entry(DateTime.Now, level, source, msg);
        _recent.Enqueue(e);
        while (_recent.Count > MaxRecent && _recent.TryDequeue(out _)) { }
        try
        {
            lock (_fileLock)
                File.AppendAllText(LogFile, $"[{e.Time:yyyy-MM-dd HH:mm:ss}] [{level}] {source}: {msg}{Environment.NewLine}");
        }
        catch { }
        try { Logged?.Invoke(null, e); } catch { }
    }

    public static IReadOnlyList<Entry> Recent() => _recent.Reverse().ToList();

    public static void Clear()
    {
        while (_recent.TryDequeue(out _)) { }
        try { lock (_fileLock) File.WriteAllText(LogFile, ""); } catch { }
    }
}
