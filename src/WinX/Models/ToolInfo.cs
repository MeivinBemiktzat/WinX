using System;

namespace WinX.Models;

/// <summary>
/// מתאר כלי יחיד בתוך WinX. כל כלי הוא מודול עצמאי המוצג בניווט ובחיפוש.
/// </summary>
public sealed class ToolInfo
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Category { get; init; }
    public required string Glyph { get; init; }
    public string Description { get; init; } = string.Empty;
    public string[] Keywords { get; init; } = Array.Empty<string>();

    /// <summary>סוג העמוד (UserControl) שייטען לאזור התוכן.</summary>
    public required Type PageType { get; init; }

    /// <summary>האם הכלי זמין במערכת ההפעלה הנוכחית.</summary>
    public bool IsAvailable { get; set; } = true;

    /// <summary>הודעה המוצגת כאשר הכלי אינו זמין / מוגבל.</summary>
    public string? UnavailableReason { get; set; }

    public bool RequiresElevation { get; init; }

    public override string ToString() => Title;
}
