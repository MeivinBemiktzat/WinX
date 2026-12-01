using System;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace WinX.Services;

/// <summary>
/// בדיקת עדכונים מול GitHub Releases. פועלת אופליין בחן — אם אין רשת,
/// מחזירה הודעה מתאימה מבלי להיכשל.
/// </summary>
public static class UpdateService
{
    private const string ReleasesApi =
        "https://api.github.com/repos/MeivinBemiktzat/WinX/releases/latest";

    public static async Task<string> CheckAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("WinX-Updater");
            var json = await http.GetStringAsync(ReleasesApi);
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
            if (string.IsNullOrEmpty(tag)) return "לא נמצאה גרסה מפורסמת.";

            var current = Assembly.GetExecutingAssembly().GetName().Version;
            var latest = ParseVersion(tag);
            if (latest != null && current != null && latest > current)
                return $"זמין עדכון: {tag} (הגרסה הנוכחית {current.Major}.{current.Minor}.{current.Build}).";
            return "WinX מעודכן לגרסה האחרונה.";
        }
        catch
        {
            return "לא ניתן לבדוק עדכונים כעת (ייתכן שאין חיבור לרשת).";
        }
    }

    private static Version? ParseVersion(string tag)
    {
        tag = tag.TrimStart('v', 'V');
        return Version.TryParse(tag, out var v) ? v : null;
    }
}
