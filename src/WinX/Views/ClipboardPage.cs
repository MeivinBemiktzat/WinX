using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using WinX.Helpers;
using WinX.Services;

namespace WinX.Views;

public sealed class ClipboardPage : ToolPage
{
    protected override string ToolId => "clipboard";

    private sealed class ClipItem
    {
        public string Text { get; set; } = "";
        public bool Pinned { get; set; }
        public DateTime Time { get; set; } = DateTime.Now;
    }

    private readonly List<ClipItem> _items = new();
    private readonly StackPanel _listPanel = new() { Spacing = 8 };
    private readonly TextBox _search = new() { PlaceholderText = "חיפוש בהיסטוריה...", Width = 260 };
    private string HistoryFile => Path.Combine(SettingsService.Instance.DataDirectory, "clipboard.json");
    private static bool _hooked;

    protected override void BuildContent(StackPanel root)
    {
        LoadHistory();
        root.Children.Add(Ui.Info("מנהל לוח",
            "ההעתקות שלך נשמרות כאן אוטומטית. ניתן לחפש, להצמיד פריטים ולהעתיק מחדש. הנתונים נשמרים מקומית בלבד.",
            InfoBarSeverity.Informational));

        var capture = new Button { Content = "לכוד מהלוח עכשיו" };
        capture.Click += async (_, _) => await CaptureNow();
        var clear = new Button { Content = "נקה לא-מוצמדים" };
        clear.Click += (_, _) => { _items.RemoveAll(i => !i.Pinned); Save(); Render(); };
        _search.TextChanged += (_, _) => Render();
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { capture, clear, _search } });

        // תבניות טקסט
        var tmplBox = new TextBox { PlaceholderText = "הוסף תבנית טקסט מוכנה...", Width = 320 };
        var addTmpl = new Button { Content = "שמור תבנית" };
        addTmpl.Click += (_, _) => { if (tmplBox.Text.Trim().Length > 0) { _items.Insert(0, new ClipItem { Text = tmplBox.Text, Pinned = true }); tmplBox.Text = ""; Save(); Render(); } };
        root.Children.Add(Ui.Card(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { tmplBox, addTmpl } }, "תבניות טקסט"));

        root.Children.Add(Ui.Card(_listPanel, "פריטים"));
        Render();
        HookClipboard();
    }

    private void HookClipboard()
    {
        if (_hooked) return;
        try { Clipboard.ContentChanged += async (_, _) => await CaptureNow(); _hooked = true; }
        catch { }
    }

    private async System.Threading.Tasks.Task CaptureNow()
    {
        try
        {
            var content = Clipboard.GetContent();
            if (content.Contains(StandardDataFormats.Text))
            {
                var text = await content.GetTextAsync();
                if (!string.IsNullOrWhiteSpace(text) && _items.FirstOrDefault()?.Text != text)
                {
                    if (!_items.Any(i => i.Text == text && i.Pinned))
                        _items.Insert(0, new ClipItem { Text = text });
                    while (_items.Count(i => !i.Pinned) > 50)
                        _items.Remove(_items.Last(i => !i.Pinned));
                    Save(); Render();
                }
            }
        }
        catch { }
    }

    private void Render()
    {
        _listPanel.Children.Clear();
        var q = _search.Text?.Trim() ?? "";
        var view = _items
            .Where(i => q.Length == 0 || i.Text.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(i => i.Pinned).ThenByDescending(i => i.Time);
        foreach (var it in view) _listPanel.Children.Add(Row(it));
        if (!_listPanel.Children.Any())
            _listPanel.Children.Add(new TextBlock { Text = "אין פריטים.", Opacity = 0.6 });
    }

    private Grid Row(ClipItem it)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var preview = it.Text.Length > 140 ? it.Text[..140] + "…" : it.Text;
        var tb = new TextBlock { Text = preview.Replace("\n", " "), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(tb, 0);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var copy = new Button { Content = new FontIcon { Glyph = "", FontSize = 14 } };
        copy.Click += (_, _) => Ui.CopyToClipboard(it.Text);
        var pin = new Button { Content = new FontIcon { Glyph = it.Pinned ? "" : "", FontSize = 14 } };
        pin.Click += (_, _) => { it.Pinned = !it.Pinned; Save(); Render(); };
        var del = new Button { Content = new FontIcon { Glyph = "", FontSize = 14 } };
        del.Click += (_, _) => { _items.Remove(it); Save(); Render(); };
        btns.Children.Add(copy); btns.Children.Add(pin); btns.Children.Add(del);
        Grid.SetColumn(btns, 1);
        g.Children.Add(tb); g.Children.Add(btns);
        return g;
    }

    private void LoadHistory()
    {
        try
        {
            if (File.Exists(HistoryFile))
            {
                var list = JsonSerializer.Deserialize<List<ClipItem>>(File.ReadAllText(HistoryFile));
                if (list != null) { _items.Clear(); _items.AddRange(list); }
            }
        }
        catch { }
    }

    private void Save()
    {
        try { File.WriteAllText(HistoryFile, JsonSerializer.Serialize(_items)); } catch { }
    }
}
