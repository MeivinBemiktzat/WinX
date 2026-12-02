using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WinX.Models;

namespace WinX.Services;

/// <summary>
/// מנוע תוכן מרכזי. אוסף מערוצי התוכן הנתמכים (ממשקי JSON ציבוריים) בלבד.
/// מופרד לחלוטין מהתצוגה — כל צורת הצגה צורכת את אותו מנוע.
/// כל הבקשות הן GET רגילות, זהות לאלו שדפדפן מבצע; ללא התחברות וללא עקיפת חסימות.
/// </summary>
public sealed class FeedService
{
    private static readonly Lazy<FeedService> _inst = new(() => new FeedService());
    public static FeedService Instance => _inst.Value;

    private readonly string _dir;
    private readonly HttpClient _http;
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    public List<FeedSource> Sources { get; private set; } = new();
    public List<FeedChannel> Channels { get; private set; } = new();
    public FeedSettings Settings { get; private set; } = new();
    private List<FeedItem> _items = new();
    private readonly HashSet<string> _readIds = new();

    private System.Timers.Timer? _timer;
    private bool _refreshing;

    public event EventHandler? Updated;
    public event EventHandler<List<FeedItem>>? NewItemsArrived;

    private FeedService()
    {
        _dir = Path.Combine(SettingsService.Instance.DataDirectory, "Content");
        Directory.CreateDirectory(_dir);
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) WinX/1.0");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/plain, */*");
        Load();
    }

    // ================= persistence =================
    private string P(string f) => Path.Combine(_dir, f);

    private void Load()
    {
        Sources = ReadJson<List<FeedSource>>("sources.json") ?? new();
        Channels = ReadJson<List<FeedChannel>>("channels.json") ?? new();
        Settings = ReadJson<FeedSettings>("settings.json") ?? new();
        _items = ReadJson<List<FeedItem>>("items.json") ?? new();
        foreach (var it in _items.Where(i => i.IsRead)) _readIds.Add(it.Id);
        SyncSupportedSources();
    }

    private T? ReadJson<T>(string f)
    {
        try { return File.Exists(P(f)) ? JsonSerializer.Deserialize<T>(File.ReadAllText(P(f))) : default; }
        catch (Exception ex) { Log.Error("Content", ex); return default; }
    }

    public void SaveSources() => Write("sources.json", Sources);
    public void SaveChannels() => Write("channels.json", Channels);
    public void SaveSettings() => Write("settings.json", Settings);
    private void SaveItems() => Write("items.json", _items.Take(1000).ToList());
    private void Write(string f, object o) { try { File.WriteAllText(P(f), JsonSerializer.Serialize(o, _json)); } catch (Exception ex) { Log.Error("Content", ex); } }

    /// <summary>מסנכרן את רשימת המקורות לרשימת המקורות הנתמכים בלבד
    /// (שומר העדפות משתמש כמו מופעל/מוסתר/קטגוריה עבור קיימים).</summary>
    private void SyncSupportedSources()
    {
        var defaults = SupportedSources.Build();
        var map = Sources.ToDictionary(s => s.Id, s => s);
        var merged = new List<FeedSource>();
        foreach (var d in defaults)
        {
            if (map.TryGetValue(d.Id, out var existing))
            {
                // שמירת העדפות משתמש, עדכון שדות המנוע
                d.Enabled = existing.Enabled;
                d.Hidden = existing.Hidden;
                d.MutedUntilIso = existing.MutedUntilIso;
                if (!string.IsNullOrWhiteSpace(existing.Category)) d.Category = existing.Category;
                d.LastError = existing.LastError;
                d.ItemCount = existing.ItemCount;
            }
            merged.Add(d);
        }
        Sources = merged;
        SaveSources();
    }

    // ================= sources management (רק ניהול, ללא הוספה חופשית) =================
    public void MuteSource(FeedSource s, TimeSpan dur) { s.MutedUntilIso = DateTime.Now.Add(dur).ToString("o"); SaveSources(); }
    public void UnmuteSource(FeedSource s) { s.MutedUntilIso = null; SaveSources(); }

    // ================= refresh =================
    public void StartAutoRefresh()
    {
        _timer?.Dispose();
        if (!Settings.AutoRefresh) { _ = RefreshAllAsync(); return; }
        _timer = new System.Timers.Timer(Math.Max(2, Settings.RefreshMinutes) * 60_000) { AutoReset = true };
        _timer.Elapsed += async (_, _) => await RefreshAllAsync();
        _timer.Start();
        _ = RefreshAllAsync();
    }

    public async Task RefreshAllAsync()
    {
        if (_refreshing) return;
        _refreshing = true;
        var newItems = new List<FeedItem>();
        try
        {
            foreach (var src in Sources.Where(s => s.Enabled))
            {
                try
                {
                    var fetched = await FetchSourceAsync(src);
                    src.LastError = null; src.LastFetchIso = DateTime.Now.ToString("o"); src.ItemCount = fetched.Count;
                    foreach (var it in fetched)
                    {
                        if (_items.Any(x => x.Id == it.Id)) continue;
                        if (Settings.MergeDuplicates && _items.Any(x => Norm(x.Title) == Norm(it.Title) && it.Title.Length > 8)) continue;
                        it.IsRead = _readIds.Contains(it.Id);
                        _items.Add(it); newItems.Add(it);
                    }
                }
                catch (Exception ex) { src.LastError = ex.Message; Log.Warn("Content", $"'{src.Name}' failed: {ex.Message}"); }
            }
            _items = _items.OrderByDescending(i => i.Published).Take(1000).ToList();
            SaveSources(); SaveItems();
        }
        finally { _refreshing = false; }

        try { Updated?.Invoke(this, EventArgs.Empty); } catch { }
        if (newItems.Count > 0) { try { NewItemsArrived?.Invoke(this, newItems); } catch { } }
    }

    private async Task<List<FeedItem>> FetchSourceAsync(FeedSource src)
    {
        var body = await _http.GetStringAsync(src.Url);
        using var doc = JsonDocument.Parse(body);
        return src.Platform switch
        {
            "hateder" => ParseHateder(doc.RootElement, src),
            "authenti" => ParseAuthenti(doc.RootElement, src),
            "emess" => ParseEmess(doc.RootElement, src),
            "hmnews" => ParseHmnews(doc.RootElement, src),
            _ => ParseChat(doc.RootElement, src),
        };
    }

    private static JsonElement? Arr(JsonElement root, string prop)
    {
        if (root.ValueKind == JsonValueKind.Array) return root;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(prop, out var a) && a.ValueKind == JsonValueKind.Array) return a;
        return null;
    }

    private List<FeedItem> ParseChat(JsonElement root, FeedSource src)
    {
        var list = new List<FeedItem>();
        var arr = Arr(root, "messages");
        if (arr == null) return list;
        var origin = Origin(src.Url);
        foreach (var el in arr.Value.EnumerateArray().Take(40))
        {
            if (GetBool(el, "deleted")) continue;
            var text = GetStr(el, "text");
            if (string.IsNullOrWhiteSpace(text)) continue;
            var (title, summary, img) = ParseMarkdown(text, origin);
            list.Add(Make(src, Id(el), title, summary, img, GetTime(el, "timestamp", "ts", "time")));
        }
        return list;
    }

    private List<FeedItem> ParseHateder(JsonElement root, FeedSource src)
    {
        var list = new List<FeedItem>();
        var arr = Arr(root, "messages");
        if (arr == null) return list;
        var origin = Origin(src.Url);
        foreach (var el in arr.Value.EnumerateArray().Take(40))
        {
            var text = GetStr(el, "text");
            var lead = GetStr(el, "lead");
            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(lead)) continue;
            var (title, summary, img) = ParseMarkdown(string.IsNullOrWhiteSpace(text) ? lead : text, origin);
            if (!string.IsNullOrWhiteSpace(lead)) title = Clean(lead);
            var media = GetStr(el, "media");
            var mediaUrl = GetStr(el, "media_url");
            if (media == "image" && !string.IsNullOrEmpty(mediaUrl)) img = mediaUrl;
            list.Add(Make(src, Id(el), title, summary, img, GetTime(el, "ts", "time", "timestamp")));
        }
        return list;
    }

    private List<FeedItem> ParseAuthenti(JsonElement root, FeedSource src)
    {
        var list = new List<FeedItem>();
        var arr = Arr(root, "messages");
        if (arr == null) return list;
        foreach (var el in arr.Value.EnumerateArray().Take(50))
        {
            var desc = GetStr(el, "description");
            if (string.IsNullOrWhiteSpace(desc)) desc = GetStr(el, "title");
            var (title, summary, _) = ParseMarkdown(desc, "");
            list.Add(Make(src, Id(el), title, summary, null, GetTime(el, "created_at")));
        }
        return list;
    }

    private List<FeedItem> ParseEmess(JsonElement root, FeedSource src)
    {
        var list = new List<FeedItem>();
        var arr = Arr(root, "feed");
        if (arr == null) return list;
        foreach (var el in arr.Value.EnumerateArray().Take(50))
        {
            var content = GetStr(el, "content");
            if (string.IsNullOrWhiteSpace(content)) continue;
            var (title, summary, img) = ParseMarkdown(content, "");
            list.Add(Make(src, Id(el), title, summary, img, GetTime(el, "date")));
        }
        return list;
    }

    private List<FeedItem> ParseHmnews(JsonElement root, FeedSource src)
    {
        var list = new List<FeedItem>();
        if (root.ValueKind != JsonValueKind.Array) return list;
        foreach (var el in root.EnumerateArray().Take(30))
        {
            string t = "";
            if (el.TryGetProperty("title", out var tt) && tt.ValueKind == JsonValueKind.Object) t = GetStr(tt, "rendered");
            if (string.IsNullOrWhiteSpace(t)) continue;
            var (title, summary, _) = ParseMarkdown(System.Net.WebUtility.HtmlDecode(Regex.Replace(t, "<[^>]+>", " ")), "");
            var link = GetStr(el, "link");
            var item = Make(src, Id(el), title, summary, null, GetTime(el, "date", "date_gmt"));
            if (!string.IsNullOrEmpty(link)) item.Link = link;
            list.Add(item);
        }
        return list;
    }

    private FeedItem Make(FeedSource src, string rawId, string title, string summary, string? img, DateTime time)
    {
        var fi = new FeedItem
        {
            SourceId = src.Id, SourceName = src.Name, Category = src.Category,
            Title = string.IsNullOrWhiteSpace(title) ? "(ללא כותרת)" : title,
            Summary = summary.Length > 500 ? summary[..500] + "…" : summary,
            Link = string.IsNullOrEmpty(src.SiteUrl) ? src.Url : src.SiteUrl,
            ImageUrl = img, Published = time
        };
        fi.Id = Hash(src.Id + ":" + rawId);
        return fi;
    }

    // ================= queries =================
    public IEnumerable<FeedItem> Query(IEnumerable<string>? sourceIds = null, IEnumerable<string>? categories = null,
        IEnumerable<string>? keywords = null, string? search = null, bool savedOnly = false, bool unreadOnly = false)
    {
        IEnumerable<FeedItem> q = _items;
        var hidden = Sources.Where(s => s.Hidden || s.IsMuted).Select(s => s.Id).ToHashSet();
        q = q.Where(i => !hidden.Contains(i.SourceId));
        if (Settings.BlockedWords.Count > 0)
            q = q.Where(i => !Settings.BlockedWords.Any(b => b.Length > 0 && (i.Title.Contains(b, StringComparison.OrdinalIgnoreCase) || i.Summary.Contains(b, StringComparison.OrdinalIgnoreCase))));
        if (sourceIds != null) { var set = sourceIds.ToHashSet(); q = q.Where(i => set.Contains(i.SourceId)); }
        if (categories != null) { var set = categories.ToHashSet(); q = q.Where(i => set.Contains(i.Category)); }
        if (keywords != null) { var kw = keywords.Where(k => k.Length > 0).ToList(); if (kw.Count > 0) q = q.Where(i => kw.Any(k => i.Title.Contains(k, StringComparison.OrdinalIgnoreCase) || i.Summary.Contains(k, StringComparison.OrdinalIgnoreCase))); }
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(i => i.Title.Contains(search, StringComparison.OrdinalIgnoreCase) || i.Summary.Contains(search, StringComparison.OrdinalIgnoreCase) || i.SourceName.Contains(search, StringComparison.OrdinalIgnoreCase));
        if (savedOnly) q = q.Where(i => i.IsSaved);
        if (unreadOnly) q = q.Where(i => !i.IsRead);
        return q.OrderByDescending(i => i.Published);
    }

    public IEnumerable<FeedItem> ForChannel(FeedChannel ch)
        => Query(ch.SourceIds.Count > 0 ? ch.SourceIds : null, ch.Categories.Count > 0 ? ch.Categories : null, ch.Keywords.Count > 0 ? ch.Keywords : null);

    public IEnumerable<string> AllCategories => Sources.Select(s => s.Category).Distinct();
    public int UnreadCount => Query(unreadOnly: true).Count();

    public void MarkRead(FeedItem it) { it.IsRead = true; _readIds.Add(it.Id); SaveItems(); }
    public void MarkAllRead() { foreach (var i in _items) { i.IsRead = true; _readIds.Add(i.Id); } SaveItems(); Updated?.Invoke(this, EventArgs.Empty); }
    public void ToggleSaved(FeedItem it) { it.IsSaved = !it.IsSaved; SaveItems(); }

    // ================= markdown / helpers =================
    private static (string title, string summary, string? img) ParseMarkdown(string text, string origin)
    {
        string? img = null;
        var m = Regex.Match(text, @"\[!?image-embedded[^\]]*\]\(([^)\s#]+)", RegexOptions.IgnoreCase);
        if (m.Success)
        {
            img = m.Groups[1].Value;
            if (img.StartsWith("/") && !string.IsNullOrEmpty(origin)) img = origin + img;
        }
        // הסרת כל קישורי המדיה המוטבעים
        text = Regex.Replace(text, @"\[!?(?:image|video|audio|quote)-embedded[^\]]*\]\([^)]*\)", " ", RegexOptions.IgnoreCase);
        text = Clean(text);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        string title = lines.Count > 0 ? lines[0] : text;
        string summary = lines.Count > 1 ? string.Join(" ", lines.Skip(1)) : (title.Length > 80 ? title : "");
        if (title.Length > 160) { summary = title.Length > 160 ? title + (summary.Length > 0 ? " " + summary : "") : summary; title = title[..160] + "…"; }
        return (title, summary, img);
    }

    private static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = Regex.Replace(s, @"\[([^\]]+)\]\([^)]*\)", "$1"); // links -> text
        s = s.Replace("**", "").Replace("__", "");
        s = Regex.Replace(s, @"(?<!\w)[*_](.+?)[*_](?!\w)", "$1"); // bold/italic markers
        s = System.Net.WebUtility.HtmlDecode(s);
        s = Regex.Replace(s, @"[ \t]+", " ");
        return s.Trim();
    }

    private static string GetStr(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static bool GetBool(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.True;
    private static string Id(JsonElement el)
    {
        if (el.TryGetProperty("id", out var v))
            return v.ValueKind == JsonValueKind.Number ? v.GetRawText() : (v.GetString() ?? Guid.NewGuid().ToString("N")[..8]);
        return Guid.NewGuid().ToString("N")[..8];
    }
    private static DateTime GetTime(JsonElement el, params string[] props)
    {
        foreach (var p in props)
        {
            if (el.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String)
            {
                var s = v.GetString();
                if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                    return dto.LocalDateTime;
                if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    return dt;
            }
            if (el.TryGetProperty(p, out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt64(out var unix))
                return DateTimeOffset.FromUnixTimeSeconds(unix > 9_999_999_999 ? unix / 1000 : unix).LocalDateTime;
        }
        return DateTime.Now;
    }
    private static string Origin(string url) { try { var u = new Uri(url); return $"{u.Scheme}://{u.Host}"; } catch { return ""; } }
    private static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-zא-ת0-9]", "");
    private static string Hash(string s) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(s)))[..16];
}
