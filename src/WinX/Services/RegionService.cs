using System;
using Microsoft.Win32;

namespace WinX.Services;

/// <summary>
/// שינוי הגדרת האזור (מדינה) של Windows — אופציה ניסיונית, מגובה והפיכה,
/// שמופעלת רק באישור מפורש של המשתמש. נועדה לבדוק אם ה-Widget Board הרשמי
/// נפתח באזורי EEA. אינה נוגעת בקבצי מערכת מוגנים או בהגדרות אבטחה.
/// </summary>
public static class RegionService
{
    private const string GeoKey = @"Control Panel\International\Geo";

    // Ireland — חברת EEA, אנגלית. GeoID 68, ISO "IE".
    public const int EeaGeoId = 68;
    public const string EeaIso = "IE";
    public const string EeaName = "אירלנד (EEA)";

    public static (string iso, string nation) GetCurrent()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(GeoKey);
            return (k?.GetValue("Name")?.ToString() ?? "", k?.GetValue("Nation")?.ToString() ?? "");
        }
        catch { return ("", ""); }
    }

    public static bool IsEea()
    {
        var (iso, _) = GetCurrent();
        return iso == EeaIso;
    }

    public static bool SetEea()
    {
        var cur = GetCurrent();
        BackupIfNeeded(cur.iso, cur.nation);
        return Write(EeaIso, EeaGeoId.ToString());
    }

    public static bool Revert()
    {
        var s = SettingsService.Instance.GetToolSetting("region", "backup_iso");
        var n = SettingsService.Instance.GetToolSetting("region", "backup_nation");
        if (string.IsNullOrEmpty(s)) return false;
        return Write(s, n);
    }

    public static string BackupDescription()
    {
        var s = SettingsService.Instance.GetToolSetting("region", "backup_iso");
        return string.IsNullOrEmpty(s) ? "—" : s;
    }

    private static void BackupIfNeeded(string iso, string nation)
    {
        if (iso == EeaIso) return; // לא לגבות מעל הגיבוי
        if (string.IsNullOrEmpty(SettingsService.Instance.GetToolSetting("region", "backup_iso")))
        {
            SettingsService.Instance.SetToolSetting("region", "backup_iso", iso);
            SettingsService.Instance.SetToolSetting("region", "backup_nation", nation);
        }
    }

    private static bool Write(string iso, string nation)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(GeoKey);
            if (k == null) return false;
            if (!string.IsNullOrEmpty(iso)) k.SetValue("Name", iso, RegistryValueKind.String);
            if (!string.IsNullOrEmpty(nation)) k.SetValue("Nation", nation, RegistryValueKind.String);
            Log.Action("Region", $"set Name={iso} Nation={nation}");
            return true;
        }
        catch (Exception ex) { Log.Error("Region", ex); return false; }
    }
}
