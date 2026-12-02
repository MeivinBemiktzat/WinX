using System;
using System.Collections.Generic;
using System.Linq;
using WinX.Models;
using WinX.Views;

namespace WinX.Services;

/// <summary>
/// המרשם המרכזי של כל הכלים בתוכנה. מנוע הניווט, החיפוש, המועדפים
/// ומערכת ההרחבות ניזונים כולם מכאן — כך הוספת כלי חדש בעתיד היא
/// הוספת רשומה אחת בלבד.
/// </summary>
public sealed class ToolRegistry
{
    private static readonly Lazy<ToolRegistry> _instance = new(() => new ToolRegistry());
    public static ToolRegistry Instance => _instance.Value;

    public IReadOnlyList<ToolInfo> Tools { get; }

    private ToolRegistry()
    {
        Tools = BuildTools();
        DetectAvailability();
    }

    public IEnumerable<string> Categories =>
        Tools.Select(t => t.Category).Distinct();

    public IEnumerable<ToolInfo> InCategory(string category) =>
        Tools.Where(t => t.Category == category);

    public ToolInfo? ById(string id) => Tools.FirstOrDefault(t => t.Id == id);

    public IEnumerable<ToolInfo> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Tools;
        query = query.Trim();
        return Tools.Where(t =>
            t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            t.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            t.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            t.Keywords.Any(k => k.Contains(query, StringComparison.OrdinalIgnoreCase)));
    }

    private void DetectAvailability()
    {
        bool win11 = Environment.OSVersion.Version.Build >= 22000;
        foreach (var t in Tools)
        {
            if (t.Id == "taskbar" && !win11)
            {
                // חלק מהכוונונים זמינים גם ב-Win10, חלק רק ב-11
            }
        }
    }

    private static List<ToolInfo> BuildTools() => new()
    {
        // ===== Live Feed =====
        new() { Id="livefeed", Title="Live Feed — עדכונים", Category="פיד", Glyph="",
            Description="מנוע תוכן מרכזי: חדשות, בלוגים ו-RSS/Atom, עם חיפוש, שמירה וסינון.", PageType=typeof(FeedReaderPage),
            Keywords=new[]{"feed","rss","חדשות","פיד","news","עדכונים","atom"} },
        new() { Id="feedcenter", Title="מרכז הערוצים", Category="פיד", Glyph="",
            Description="ניהול מקורות, ערוצים אישיים, והיכן התוכן מוצג: ווידג'טים, חלונית צד, מגש והתראות.", PageType=typeof(FeedCenterPage),
            Keywords=new[]{"feed","ערוצים","מקורות","channels","sources","מרכז"} },

        // ===== עיצוב וסביבות =====
        new() { Id="experiences", Title="עיצובים וסביבות", Category="עיצוב", Glyph="",
            Description="החלפת מראה ותחושה של Windows: Mac, Android, Glass, Minimal, Gaming ועוד — עם תצוגה מקדימה וחזרה.", PageType=typeof(ExperiencesPage),
            Keywords=new[]{"experience","עיצוב","mac","android","glass","retro","theme","סביבה","מראה"} },
        new() { Id="tweaks", Title="כוונונים ונוחות", Category="עיצוב", Glyph="",
            Description="עשרות כוונונים אמיתיים למראה ולנוחות שאינם זמינים בקלות בהגדרות, כולל תפריט קליק-ימני קלאסי.", PageType=typeof(TweaksPage),
            Keywords=new[]{"tweak","כוונון","נוחות","registry","context menu","explorer"} },

        // ===== התאמת שולחן עבודה =====
        new() { Id="dock", Title="Dock צף", Category="שולחן עבודה", Glyph="",
            Description="סרגל אפליקציות צף תמיד-מעל עם אייקונים אמיתיים, בכל קצה מסך.", PageType=typeof(DockPage),
            Keywords=new[]{"dock","סרגל","משגר","צף"} },
        new() { Id="widgets", Title="ווידג'טים", Category="שולחן עבודה", Glyph="",
            Description="מעל 50 ווידג'טים צפים לשולחן העבודה + יצירת ווידג'ט מותאם אישית, עם תצוגה מקדימה.", PageType=typeof(WidgetsPage),
            Keywords=new[]{"widget","ווידגט","שעון","מזג","פתק","gadget"} },
        new() { Id="notes", Title="פתקים צפים", Category="שולחן עבודה", Glyph="",
            Description="פתקים ממוקמים על שולחן העבודה, נשמרים אוטומטית.", PageType=typeof(NotesPage),
            Keywords=new[]{"notes","פתק","sticky","תזכורת"} },
        new() { Id="theme", Title="ערכות נושא ואפקטים", Category="שולחן עבודה", Glyph="",
            Description="ערכת צבע, אפקטי שקיפות, Mica ו-Acrylic, גוון הדגשה.", PageType=typeof(ThemePage),
            Keywords=new[]{"theme","ערכה","צבע","mica","acrylic","טשטוש"} },
        new() { Id="workspaces", Title="סביבות עבודה", Category="שולחן עבודה", Glyph="",
            Description="שמירת קבוצות תוכנות ופתיחתן יחד כסביבת עבודה.", PageType=typeof(WorkspacesPage),
            Keywords=new[]{"workspace","סביבה","פרופיל","קבוצה"} },

        // ===== שורת משימות ותפריט התחל =====
        new() { Id="taskbar", Title="שורת המשימות ותפריט התחל", Category="שורת משימות", Glyph="",
            Description="כוונונים מתקדמים לשורת המשימות ולתפריט התחל (הפיך).", PageType=typeof(TaskbarPage),
            RequiresElevation=false, Keywords=new[]{"taskbar","שורת משימות","start","התחל"} },

        // ===== ניהול חלונות =====
        new() { Id="windows", Title="מנהל חלונות", Category="חלונות", Glyph="",
            Description="שקיפות חלונות, הצמדה מעל הכול, מיקום וגודל, תבניות חלוקה.", PageType=typeof(WindowManagerPage),
            Keywords=new[]{"window","חלון","topmost","שקיפות","snap","הצמדה"} },

        // ===== עכבר ומקלדת =====
        new() { Id="keystroke", Title="הצגת מקשים ולחיצות", Category="עכבר ומקלדת", Glyph="",
            Description="הצגת המקשים הנלחצים והדגשת לחיצות עכבר — להדרכות והקלטות.", PageType=typeof(KeystrokePage),
            Keywords=new[]{"keystroke","מקש","עכבר","hook","הדגשה"} },

        // ===== כלי מערכת מתקדמים =====
        new() { Id="processes", Title="מנהל תהליכים", Category="מערכת", Glyph="",
            Description="צפייה בתהליכים, שימוש בזיכרון, סיום תהליך ופתיחת מיקום.", PageType=typeof(ProcessManagerPage),
            Keywords=new[]{"process","תהליך","task","זיכרון","cpu"} },
        new() { Id="startup", Title="תוכנות אתחול", Category="מערכת", Glyph="",
            Description="ניהול התוכנות הנפתחות עם הפעלת Windows (הפעלה/השבתה).", PageType=typeof(StartupPage),
            Keywords=new[]{"startup","אתחול","הפעלה","boot"} },
        new() { Id="services", Title="שירותי Windows", Category="מערכת", Glyph="",
            Description="צפייה בשירותי המערכת, הפעלה ועצירה.", PageType=typeof(ServicesPage), RequiresElevation=true,
            Keywords=new[]{"service","שירות","services"} },
        new() { Id="envvars", Title="משתני סביבה", Category="מערכת", Glyph="",
            Description="עריכת משתני הסביבה של המשתמש והמערכת.", PageType=typeof(EnvVarsPage),
            Keywords=new[]{"env","משתנה","path","סביבה"} },
        new() { Id="sysinfo", Title="מידע מערכת וחומרה", Category="מערכת", Glyph="",
            Description="מרכז מידע מפורט על המעבד, הזיכרון, הדיסקים והמערכת.", PageType=typeof(SystemInfoPage),
            Keywords=new[]{"info","מידע","חומרה","hardware","cpu","ram"} },
        new() { Id="perf", Title="ניטור ביצועים", Category="מערכת", Glyph="",
            Description="ניטור חי של מעבד, זיכרון ודיסק עם גרפים.", PageType=typeof(PerfMonitorPage),
            Keywords=new[]{"performance","ביצועים","ניטור","monitor","גרף"} },

        // ===== כלי מסך =====
        new() { Id="ruler", Title="סרגל מסך", Category="מסך", Glyph="",
            Description="מדידת אזורים ומרחקים על המסך בפיקסלים.", PageType=typeof(ScreenRulerPage),
            Keywords=new[]{"ruler","סרגל","מדידה","pixel"} },
        new() { Id="color", Title="בוחן צבעים", Category="מסך", Glyph="",
            Description="דגימת צבע מכל נקודה במסך, הצגת HEX/RGB/HSL והעתקה.", PageType=typeof(ColorInspectorPage),
            Keywords=new[]{"color","צבע","pick","hex","rgb","דגימה"} },
        new() { Id="capture", Title="צילום מסך", Category="מסך", Glyph="",
            Description="צילום מסך מלא או חלון ושמירה כקובץ.", PageType=typeof(ScreenCapturePage),
            Keywords=new[]{"screenshot","צילום","מסך","capture"} },
        new() { Id="magnifier", Title="זכוכית מגדלת", Category="מסך", Glyph="",
            Description="הגדלת אזור סביב הסמן בזמן אמת.", PageType=typeof(MagnifierPage),
            Keywords=new[]{"magnifier","זכוכית","הגדלה","zoom"} },

        // ===== מנהל לוח =====
        new() { Id="clipboard", Title="מנהל לוח", Category="לוח", Glyph="",
            Description="היסטוריית העתקות, הצמדת פריטים, חיפוש ותבניות טקסט.", PageType=typeof(ClipboardPage),
            Keywords=new[]{"clipboard","לוח","העתקה","היסטוריה"} },

        // ===== אוטומציה =====
        new() { Id="rename", Title="שינוי שם באצווה", Category="אוטומציה", Glyph="",
            Description="שינוי שם של קבצים רבים לפי תבנית, מספור והחלפה.", PageType=typeof(BatchRenamePage),
            Keywords=new[]{"rename","שם","batch","אצווה","קבצים"} },
        new() { Id="automation", Title="פעולות אוטומטיות", Category="אוטומציה", Glyph="",
            Description="בניית תהליכים מרובי-שלבים: העתקה, גיבוי והרצת פקודות.", PageType=typeof(AutomationPage),
            Keywords=new[]{"automation","אוטומציה","משימה","flow","טריגר"} },

        // ===== פעולות מהירות =====
        new() { Id="launcher", Title="משגר מהיר", Category="מהיר", Glyph="",
            Description="חיפוש והפעלת תוכנות, קבצים ופקודות במהירות.", PageType=typeof(QuickLauncherPage),
            Keywords=new[]{"launcher","משגר","חיפוש","run","הפעלה"} },
        new() { Id="folders", Title="תיקיות מיוחדות", Category="מהיר", Glyph="",
            Description="גישה מהירה לתיקיות מערכת מוסתרות ושימושיות.", PageType=typeof(SpecialFoldersPage),
            Keywords=new[]{"folder","תיקייה","shell","מיוחד"} },

        // ===== גיבוי ושחזור =====
        new() { Id="backup", Title="גיבוי ושחזור", Category="גיבוי", Glyph="",
            Description="גיבוי הגדרות התוכנה, שחזור והיסטוריית שינויים.", PageType=typeof(BackupPage),
            Keywords=new[]{"backup","גיבוי","restore","שחזור"} },

        // ===== ממיר אוניברסלי =====
        new() { Id="imagetools", Title="כלי תמונות", Category="ממיר", Glyph="",
            Description="שינוי גודל והמרת פורמט לתמונות, כולל עיבוד באצווה.", PageType=typeof(ImageToolsPage),
            Keywords=new[]{"image","תמונה","resize","convert","png","jpg"} },
        new() { Id="converter", Title="ממיר יחידות וטקסט", Category="ממיר", Glyph="",
            Description="המרת יחידות, בסיסי ספירה, קידוד טקסט וזמן.", PageType=typeof(ConverterPage),
            Keywords=new[]{"convert","המרה","יחידה","base64","hex","unit"} },

        // ===== כלים נוספים / מקוריים =====
        new() { Id="security", Title="כלי אבטחה", Category="נוספים", Glyph="",
            Description="גנרטור סיסמאות חזקות, חישוב Hash והצפנת טקסט.", PageType=typeof(SecurityToolsPage),
            Keywords=new[]{"password","סיסמה","hash","sha","הצפנה","security"} },
        new() { Id="network", Title="מידע רשת", Category="נוספים", Glyph="",
            Description="כתובות IP, מתאמי רשת, בדיקת חיבור ו-DNS.", PageType=typeof(NetworkPage),
            Keywords=new[]{"network","רשת","ip","ping","dns"} },
        new() { Id="cleanup", Title="ניקוי מערכת", Category="נוספים", Glyph="",
            Description="איתור וניקוי קבצים זמניים ומטמונים לשחרור מקום.", PageType=typeof(CleanupPage),
            Keywords=new[]{"cleanup","ניקוי","temp","זמני","מקום"} },
        new() { Id="duplicates", Title="מאתר כפילויות", Category="נוספים", Glyph="",
            Description="איתור קבצים כפולים לפי תוכן (Hash) בתוך תיקייה.", PageType=typeof(DuplicatesPage),
            Keywords=new[]{"duplicate","כפילות","כפול","hash"} },
        new() { Id="timetools", Title="כלי זמן", Category="נוספים", Glyph="",
            Description="שעון, טיימר, שעון עצר וטכניקת פומודורו.", PageType=typeof(TimeToolsPage),
            Keywords=new[]{"time","שעון","טיימר","pomodoro","stopwatch"} },
        new() { Id="hosts", Title="עורך Hosts", Category="נוספים", Glyph="",
            Description="עריכת קובץ ה-hosts של Windows בבטחה עם גיבוי.", PageType=typeof(HostsEditorPage), RequiresElevation=true,
            Keywords=new[]{"hosts","dns","חסימה","block"} },
        new() { Id="power", Title="מתכנני צריכת חשמל", Category="נוספים", Glyph="",
            Description="החלפת תוכנית צריכת חשמל ופעולות כיבוי מתוזמן.", PageType=typeof(PowerPage),
            Keywords=new[]{"power","חשמל","סוללה","shutdown","כיבוי"} },

        // ===== ניהול =====
        new() { Id="activitylog", Title="היסטוריית פעולות", Category="ניהול", Glyph="",
            Description="יומן כל הפעולות, השינויים והשגיאות של WinX.", PageType=typeof(ActivityLogPage),
            Keywords=new[]{"log","היסטוריה","יומן","פעולות"} },
        new() { Id="modules", Title="מודולים והרחבות", Category="ניהול", Glyph="",
            Description="הפעלה וכיבוי של מודולים והצגת ההרשאות הדרושות.", PageType=typeof(ModulesPage),
            Keywords=new[]{"modules","מודול","הרחבה","extension"} },
    };
}
