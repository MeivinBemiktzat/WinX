using System;
using System.Collections.Generic;

namespace WinX.Models;

/// <summary>מופע ווידג'ט על שולחן העבודה (נשמר מקומית).</summary>
public sealed class WidgetInstance
{
    public string InstanceId { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string TypeId { get; set; } = "";
    public string Title { get; set; } = "";
    public double X { get; set; } = 200;
    public double Y { get; set; } = 200;
    public int Width { get; set; } = 220;
    public int Height { get; set; } = 140;
    public string Accent { get; set; } = "#0078D7";
    public Dictionary<string, string> Config { get; set; } = new();

    public string Get(string key, string def = "") => Config.TryGetValue(key, out var v) ? v : def;
    public void Set(string key, string val) => Config[key] = val;
}
