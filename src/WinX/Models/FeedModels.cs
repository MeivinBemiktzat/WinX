using System;
using System.Collections.Generic;

namespace WinX.Models;

/// <summary>מקור תוכן (RSS/Atom).</summary>
public sealed class FeedSource
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string SiteUrl { get; set; } = "";
    public string Platform { get; set; } = "chat";
    public string Variant { get; set; } = "thechats";
    public string Logo { get; set; } = "";
    public string Category { get; set; } = "כללי";
    public bool Enabled { get; set; } = true;
    public bool Hidden { get; set; } = false;
    public string? MutedUntilIso { get; set; }
    public string AccentHex { get; set; } = "#0078D7";

    public string? LastError { get; set; }
    public string? LastFetchIso { get; set; }
    public int ItemCount { get; set; }

    public bool IsMuted => MutedUntilIso != null && DateTime.TryParse(MutedUntilIso, out var t) && t > DateTime.Now;
}

/// <summary>ידיעה בודדת.</summary>
public sealed class FeedItem
{
    public string Id { get; set; } = "";          // hash יציב
    public string SourceId { get; set; } = "";
    public string SourceName { get; set; } = "";
    public string Category { get; set; } = "כללי";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Link { get; set; } = "";
    public string? ImageUrl { get; set; }
    public DateTime Published { get; set; } = DateTime.Now;
    public bool IsRead { get; set; }
    public bool IsSaved { get; set; }
}

/// <summary>ערוץ אישי — צירוף מקורות/קטגוריות/מילות מפתח.</summary>
public sealed class FeedChannel
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public List<string> SourceIds { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public List<string> Keywords { get; set; } = new();
    public string Glyph { get; set; } = "";
}

/// <summary>הגדרות מרכז הערוצים (צורות הצגה).</summary>
public sealed class FeedSettings
{
    public int RefreshMinutes { get; set; } = 15;
    public bool AutoRefresh { get; set; } = true;

    // התראות
    public bool NotificationsEnabled { get; set; } = false;
    public List<string> NotifyKeywords { get; set; } = new();
    public List<string> NotifySourceIds { get; set; } = new();
    public bool NotifyAllNew { get; set; } = false;

    // חלונית צד
    public bool SidePanelEnabled { get; set; } = false;
    public string SidePanelEdge { get; set; } = "right"; // left/right
    public string? SidePanelChannelId { get; set; }

    // מגש
    public bool TrayFeedEnabled { get; set; } = true;

    // סינון גלובלי
    public List<string> BlockedWords { get; set; } = new();
    public bool MergeDuplicates { get; set; } = true;
}
