using System.Collections.Generic;
using WinX.Models;

namespace WinX.Services;

/// <summary>
/// רשימת ערוצי התוכן הנתמכים — ממשקי JSON ציבוריים בלבד.
/// </summary>
internal static class SupportedSources
{
    private static string Cat(string code) => code switch
    {
        "news" => "חדשות",
        "music" => "מוזיקה",
        "economy" => "כלכלה",
        "yeshiva" => "ישיבתי",
        "torah" => "תורה",
        "deals" => "מבצעים",
        "travel" => "טיולים",
        _ => "כללי"
    };

    private static FeedSource S(string id, string name, string site, string cat, string platform, string variant, string list, string logo)
        => new() { Id = id, Name = name, SiteUrl = site, Url = list, Category = Cat(cat), Platform = platform, Variant = variant, Logo = logo };

    public static List<FeedSource> Build() => new()
    {
        S("hagizra", "הגיזרה", "https://hagizra.news/", "news", "chat", "thechats", "https://hagizra.news/api/messages?limit=30", "https://stream.hagizra.news/2372e00f8639/STK-20260605-WA0078.webp"),
        S("hateder-pargod", "התדר - הפרגוד", "https://hateder.net/pargod", "news", "hateder", "", "https://hateder.net/api/messages?source=pargod&md=68a154a47d", ""),
        S("hateder-pargodmusic", "התדר - פרגוד מיוזיק", "https://hateder.net/pargodmusic", "music", "hateder", "", "https://hateder.net/api/messages?source=pargodmusic&md=68a154a47d", ""),
        S("black-cat", "החתול השחור", "https://black-cat.thechats.click/", "news", "chat", "thechats", "https://black-cat.thechats.click/api/messages?limit=30", ""),
        S("musiconline", "מיוזיק אונליין", "https://n.musiconline.co.il/", "music", "chat", "chatfree", "https://n.musiconline.co.il/api/messages?limit=30", ""),
        S("music-express", "מוזיקה אקספרס", "https://music-express.chatfree.app/", "music", "chat", "chatfree", "https://music-express.chatfree.app/api/messages?limit=30", ""),
        S("mesudarim", "טיפים לכלכלה נכונה", "https://mesudarim.chatfree.app/", "economy", "chat", "chatfree", "https://mesudarim.chatfree.app/api/messages?limit=30", ""),
        S("ysiva", "שטייגען", "https://ysiva.thechats.click/", "yeshiva", "chat", "thechats", "https://ysiva.thechats.click/api/messages?limit=30", ""),
        S("zirat", "זירת החדשות", "https://channel.zirat.news/", "news", "chat", "thechats", "https://channel.zirat.news/api/messages?limit=30", ""),
        S("avodot-eichut", "עבודות איכות לחרדים", "https://avodot-eichut.chatfree.app/", "economy", "chat", "chatfree", "https://avodot-eichut.chatfree.app/api/messages?limit=30", ""),
        S("yedid-nefesh", "ידיד נפש", "https://yedid-nefesh.com/", "torah", "chat", "chatfree", "https://yedid-nefesh.com/api/messages?limit=30", ""),
        S("moreshet-maran", "מורשת מרן", "https://news.moreshet-maran.com/", "news", "chat", "", "https://news.moreshet-maran.com/api/messages?limit=30", ""),
        S("mizrach", "כותל המזרח", "https://mizrach.chatfree.app/", "yeshiva", "chat", "chatfree", "https://mizrach.chatfree.app/api/messages?limit=30", ""),
        S("israelshapira", "מעיינות ונחלים - ישראל שפירא", "https://channel.israelshapira.com/", "travel", "chat", "chatfree", "https://channel.israelshapira.com/api/messages?limit=30", ""),
        S("myshemesh", "מיין שמש", "https://myshemesh.co.il/", "news", "chat", "chatfree", "https://myshemesh.co.il/api/messages?limit=30", ""),
        S("myali-mutagim", "My ali - מותגים מוסתרים", "https://myali-mutagim.chatfree.app/", "deals", "chat", "chatfree", "https://myali-mutagim.chatfree.app/api/messages?limit=30", ""),
        S("myali", "My ali - קופונים לאלי אקספרס", "https://myali.chatfree.app/", "deals", "chat", "chatfree", "https://myali.chatfree.app/api/messages?limit=30", ""),
        S("aliexpress-bazaar", "בזאר המציאות", "https://aliexpress.thechats.click/", "deals", "chat", "thechats", "https://aliexpress.thechats.click/api/messages?limit=30", ""),
        S("hakav-hacharedi", "הקו החרדי", "https://channel.hakavhacharedi.com/", "news", "chat", "thechats", "https://channel.hakavhacharedi.com/api/messages?limit=30", ""),
        S("h-news", "המוקד", "https://channel.h-news.co.il/", "news", "chat", "thechats", "https://channel.h-news.co.il/api/messages?limit=30", ""),
        S("authenti", "אותנטי ניוז", "https://authenti.newsupdates.click/", "news", "authenti", "", "https://authenti.newsupdates.click/api/get_messages_optimized.php?source=ALL_CHANNELS&last_id=0", ""),
        S("yeshiva-zucher", "ישיב'ע זוכע'ר", "https://yeshiva-zucher.chatfree.app/", "yeshiva", "chat", "chatfree", "https://yeshiva-zucher.chatfree.app/api/messages?limit=30", ""),
        S("emess", "אמס אונליין", "https://www.emess.co.il/online", "news", "emess", "", "https://www.emess.co.il/Online/Feed/0", ""),
        S("hmnews", "המחדש - מבזקים", "https://hm-news.co.il/news-flash/", "news", "hmnews", "", "https://hm-news.co.il/wp-json/wp/v2/news-flash?per_page=20&acf_format=standard&_fields=id,date,date_gmt,link,title,content,acf", ""),
    };
}
