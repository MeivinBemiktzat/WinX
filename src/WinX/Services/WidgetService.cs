using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using WinX.Models;

namespace WinX.Services;

/// <summary>ניהול מופעי ווידג'טים ושמירתם.</summary>
public sealed class WidgetService
{
    private static readonly Lazy<WidgetService> _inst = new(() => new WidgetService());
    public static WidgetService Instance => _inst.Value;

    public List<WidgetInstance> Instances { get; private set; } = new();
    private string File_ => Path.Combine(SettingsService.Instance.DataDirectory, "widgets.json");

    // מיפוי מופע -> חלון מארח (object כדי להימנע מתלות ב-Views)
    private readonly Dictionary<string, object> _windows = new();

    private WidgetService() => Load();

    public void Load()
    {
        try { if (File.Exists(File_)) Instances = JsonSerializer.Deserialize<List<WidgetInstance>>(File.ReadAllText(File_)) ?? new(); }
        catch { Instances = new(); }
    }

    public void Save()
    {
        try { File.WriteAllText(File_, JsonSerializer.Serialize(Instances, new JsonSerializerOptions { WriteIndented = true })); } catch { }
    }

    public WidgetInstance Add(WidgetInstance w) { Instances.Add(w); Save(); Log.Action("Widgets", $"added {w.TypeId}"); return w; }
    public void Remove(string instanceId)
    {
        Instances.RemoveAll(i => i.InstanceId == instanceId);
        _windows.Remove(instanceId);
        Save();
    }

    public void RegisterWindow(string instanceId, object win) => _windows[instanceId] = win;
    public object? GetWindow(string instanceId) => _windows.TryGetValue(instanceId, out var w) ? w : null;
    public bool IsOpen(string instanceId) => _windows.ContainsKey(instanceId);
    public void UnregisterWindow(string instanceId) => _windows.Remove(instanceId);
    public IEnumerable<string> OpenIds => _windows.Keys.ToList();
}
