using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.ServiceModel.Syndication;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using WinX.Models;

namespace WinX.Services;

/// <summary>
/// מנוע מרכזי לאיסוף תוכן. מופרד לחלוטין מממשקי התצוגה — כל צורת הצגה
/// (ווידג'טים, חלונית צד, מגש, התראות) צורכת את אותו מנוע.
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
        _dir = Path.Combine(SettingsService.Instance.DataDirectory, "Feed");
        Directory.CreateDirectory(_dir);
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("WinX-LiveFeed/1.0");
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
        if (Sources.Count == 0) SeedExamples();
    }

    private T? ReadJson<T>(string f)
    {
        try { return File.Exists(P(f)) ? JsonSerializer.Deserialize<T>(File.ReadAllText(P(f))) : default; }
        catch (Exception ex) { Log.Error("Feed", ex); return default; }
    }

    public void SaveSources() => Write("sources.json", Sources);
    public void SaveChannels() => Write("channels.json", Channels);
    public void SaveSettings() => Write("settings.json", Settings);
    private void SaveItems() => Write("items.json", _items.Take(800).ToList());

    private void Write(string f, object o)
    {
        try { File.WriteAllText(P(f), JsonSerializer.Serialize(o, _json)); } catch (Exception ex) { Log.Error("Feed", ex); }
    }

    private void SeedExamples()
    {
        // תבניות לדוגמה בלבד — המשתמש יכול לערוך/להחליף ולהוסיף מקורות משלו.
        // כתובות RSS נפוצות של מקורות ציבוריים; אם מקור אינו זמין יסומן כך.
        Sources.Add(new FeedSource { Name = "ynet - חדשות", Url = "https://www.ynet.co.il/Integration/StoryRss2.xml", SiteUrl = "https://www.ynet.co.il", Category = "חדשות", AccentHex = "#D32F2F" });
        Sources.Add(new FeedSource { Name = "וואלה! חדשות", Url = "https://rss.walla.co.il/feed/1?type=main", SiteUrl = "https://news.walla.co.il", Category = "חדשות", AccentHex = "#1976D2" });
        Sources.Add(new FeedSource { Name = "Google News ישראל", Url = "https://news.google.com/rss?hl=he&gl=IL&ceid=IL:he", SiteUrl = "https://news.google.com", Category = "חדשות", AccentHex = "#388E3C" });
        SaveSources();
    }

    // ================= sources management =================
    public FeedSource AddSource(string name, string url, string category = "כללי")
    {
        var s = new FeedSource { Name = name, Url = url, Category = category };
        Sources.Add(s); SaveSources();
        Log.Action("Feed", $"source added '{name}'");
        return s;
    }

    public void RemoveSource(FeedSource s) { Sources.Remove(s); SaveSources(); }
    public void MuteSource(FeedSource s, TimeSpan dur) { s.MutedUntilIso = DateTime.Now.Add(dur).ToString("o"); SaveSources(); }
    public void UnmuteSource(FeedSource s) { s.MutedUntilIso = null; SaveSources(); }

    /// <summary>זיהוי אוטומטי של כתובת RSS/Atom מתוך כתובת אתר.</summary>
    public async Task<string?> DiscoverFeedUrlAsync(string pageUrl)
    {
        try
        {
            if (!pageUrl.StartsWith("http")) pageUrl = "https://" + pageUrl;
            // אם כבר feed
            var head = await TryGet(pageUrl);
            if (head != null && (head.Contains("<rss") || head.Contains("<feed")) && head.TrimStart().StartsWith("<?xml"))
                return pageUrl;

            var html = head ?? "";
            var m = Regex.Match(html, "<link[^>]+type=[\"'](?:application/rss\\+xml|application/atom\\+xml)[\"'][^>]*>", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                var href = Regex.Match(m.Value, "href=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
                if (href.Success)
                {
                    var u = href.Groups[1].Value;
                    if (u.StartsWith("//")) u = "https:" + u;
                    else if (u.StartsWith("/")) { var b = new Uri(pageUrl); u = $"{b.Scheme}://{b.Host}{u}"; }
                    else if (!u.StartsWith("http")) u = pageUrl.TrimEnd('/') + "/" + u;
                    return u;
                }
            }
            // ניסיונות נפוצים
            foreach (var guess in new[] { "/feed", "/rss", "/feed.xml", "/rss.xml", "/atom.xml" })
            {
                try { var b = new Uri(pageUrl); var gu = $"{b.Scheme}://{b.Host}{guess}"; var t = await TryGet(gu); if (t != null && (t.Contains("<rss") || t.Contains("<feed"))) return gu; }
                catch { }
            }
        }
        catch (Exception ex) { Log.Error("Feed", ex); }
        return null;
    }

    private async Task<string?> TryGet(string url)
    {
        try { return await _http.GetStringAsync(url); } catch { return null; }
    }

    // ================= refresh =================
    public void StartAutoRefresh()
    {
        _timer?.Dispose();
        if (!Settings.AutoRefresh) return;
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
                        if (Settings.MergeDuplicates && _items.Any(x => Norm(x.Title) == Norm(it.Title))) continue;
                        it.IsRead = _readIds.Contains(it.Id);
                        _items.Add(it); newItems.Add(it);
                    }
                }
                catch (Exception ex)
                {
                    src.LastError = ex.Message;
                    Log.Warn("Feed", $"source '{src.Name}' failed: {ex.Message}");
                }
            }
            _items = _items.OrderByDescending(i => i.Published).Take(800).ToList();
            SaveSources(); SaveItems();
        }
        finally { _refreshing = false; }

        try { Updated?.Invoke(this, EventArgs.Empty); } catch { }
        if (newItems.Count > 0) { try { NewItemsArrived?.Invoke(this, newItems); } catch { } }
    }

    private async Task<List<FeedItem>> FetchSourceAsync(FeedSource src)
    {
        var list = new List<FeedItem>();
        var xml = await _http.GetStringAsync(src.Url);
        using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, MaxCharactersInDocument = 8_000_000 });
        var feed = SyndicationFeed.Load(reader);
        if (feed == null) return list;
        foreach (var item in feed.Items.Take(40))
        {
            var link = item.Links.FirstOrDefault(l => l.RelationshipType is null or "alternate")?.Uri?.ToString()
                       ?? item.Links.FirstOrDefault()?.Uri?.ToString() ?? "";
            var summary = StripHtml(item.Summary?.Text ?? (item.Content as TextSyndicationContent)?.Text ?? "");
            var fi = new FeedItem
            {
                SourceId = src.Id,
                SourceName = src.Name,
                Category = src.Category,
                Title = StripHtml(item.Title?.Text ?? "(ללא כותרת)").Trim(),
                Summary = summary.Length > 400 ? summary[..400] + "…" : summary,
                Link = link,
                Published = item.PublishDate.LocalDateTime > new DateTime(2000, 1, 1) ? item.PublishDate.LocalDateTime : (item.LastUpdatedTime.LocalDateTime > new DateTime(2000, 1, 1) ? item.LastUpdatedTime.LocalDateTime : DateTime.Now),
                ImageUrl = ExtractImage(item)
            };
            fi.Id = Hash(fi.Link.Length > 0 ? fi.Link : fi.SourceId + fi.Title);
            list.Add(fi);
        }
        return list;
    }

    private static string? ExtractImage(SyndicationItem item)
    {
        // enclosure
        var enc = item.Links.FirstOrDefault(l => l.RelationshipType == "enclosure" && (l.MediaType?.StartsWith("image") ?? false));
        if (enc != null) return enc.Uri?.ToString();
        // media:content / media:thumbnail
        foreach (var ext in item.ElementExtensions)
        {
            try
            {
                var el = ext.GetObject<XmlElement>();
                if ((el.LocalName == "content" || el.LocalName == "thumbnail") && el.Attributes["url"] != null)
                    return el.Attributes["url"]!.Value;
                var inner = el.GetElementsByTagName("*");
                foreach (XmlNode n in inner)
                    if ((n.LocalName == "content" || n.LocalName == "thumbnail") && n.Attributes?["url"] != null)
                        return n.Attributes["url"]!.Value;
            }
            catch { }
        }
        // first <img> in content/summary
        var html = (item.Content as TextSyndicationContent)?.Text ?? item.Summary?.Text ?? "";
        var m = Regex.Match(html, "<img[^>]+src=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : null;
    }

    // ================= queries =================
    public IEnumerable<FeedItem> Query(IEnumerable<string>? sourceIds = null, IEnumerable<string>? categories = null,
        IEnumerable<string>? keywords = null, string? search = null, bool savedOnly = false, bool unreadOnly = false)
    {
        IEnumerable<FeedItem> q = _items;
        var hiddenIds = Sources.Where(s => s.Hidden || s.IsMuted).Select(s => s.Id).ToHashSet();
        q = q.Where(i => !hiddenIds.Contains(i.SourceId));
        if (Settings.BlockedWords.Count > 0)
            q = q.Where(i => !Settings.BlockedWords.Any(b => b.Length > 0 && i.Title.Contains(b, StringComparison.OrdinalIgnoreCase)));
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

    // ================= import / export =================
    public string ExportOpml()
    {
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<opml version=\"1.0\"><head><title>WinX Live Feed</title></head><body>");
        foreach (var s in Sources)
            sb.AppendLine($"  <outline text=\"{Esc(s.Name)}\" title=\"{Esc(s.Name)}\" type=\"rss\" xmlUrl=\"{Esc(s.Url)}\" category=\"{Esc(s.Category)}\" />");
        sb.AppendLine("</body></opml>");
        return sb.ToString();
    }

    public int ImportOpml(string opml)
    {
        int n = 0;
        try
        {
            var doc = new XmlDocument(); doc.LoadXml(opml);
            foreach (XmlNode o in doc.GetElementsByTagName("outline"))
            {
                var url = o.Attributes?["xmlUrl"]?.Value;
                if (string.IsNullOrEmpty(url) || Sources.Any(s => s.Url == url)) continue;
                Sources.Add(new FeedSource
                {
                    Name = o.Attributes?["text"]?.Value ?? o.Attributes?["title"]?.Value ?? url,
                    Url = url,
                    Category = o.Attributes?["category"]?.Value ?? "כללי"
                });
                n++;
            }
            if (n > 0) SaveSources();
        }
        catch (Exception ex) { Log.Error("Feed", ex); }
        return n;
    }

    // ================= helpers =================
    private static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-zא-ת0-9]", "");
    private static string StripHtml(string s) => WebUtilityDecode(Regex.Replace(s ?? "", "<[^>]+>", " ")).Replace("&nbsp;", " ").Trim();
    private static string WebUtilityDecode(string s) { try { return System.Net.WebUtility.HtmlDecode(s); } catch { return s; } }
    private static string Esc(string s) => System.Security.SecurityElement.Escape(s) ?? s;
    private static string Hash(string s)
    {
        var b = SHA1.HashData(Encoding.UTF8.GetBytes(s));
        return Convert.ToHexString(b)[..16];
    }
}
