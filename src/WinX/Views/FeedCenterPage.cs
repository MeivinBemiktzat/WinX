using System;
using System.Linq;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Helpers;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

public sealed class FeedCenterPage : ToolPage
{
    protected override string ToolId => "feedcenter";
    private readonly FeedService _svc = FeedService.Instance;
    private readonly StackPanel _content = new() { Spacing = 10 };
    private int _tab;

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("מרכז הערוצים",
            "כאן מנהלים מקורות, ערוצים אישיים, והיכן התוכן מוצג — ווידג'טים, חלונית צד, מגש והתראות. כל צורת הצגה עצמאית ומשתמשת באותו מנוע תוכן.",
            InfoBarSeverity.Informational));

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        string[] names = { "מקורות", "ערוצים אישיים", "תצוגה", "מתקדם" };
        for (int i = 0; i < names.Length; i++)
        {
            int idx = i;
            var b = new Button { Content = names[i] };
            if (i == _tab) b.Style = Accent();
            b.Click += (_, _) => { _tab = idx; Rebuild(tabs, names); };
            tabs.Children.Add(b);
        }
        root.Children.Add(tabs);
        root.Children.Add(_content);
        RenderTab();
    }

    private void Rebuild(StackPanel tabs, string[] names)
    {
        for (int i = 0; i < tabs.Children.Count; i++)
            ((Button)tabs.Children[i]).Style = i == _tab ? Accent() : null;
        RenderTab();
    }

    private void RenderTab()
    {
        _content.Children.Clear();
        switch (_tab)
        {
            case 0: Sources(); break;
            case 1: Channels(); break;
            case 2: Display(); break;
            case 3: Advanced(); break;
        }
    }

    private static Style? Accent() => Application.Current.Resources.TryGetValue("AccentButtonStyle", out var s) ? s as Style : null;

    // ===================== מקורות =====================
    private void Sources()
    {
        var urlBox = new TextBox { PlaceholderText = "הדבק כתובת אתר או RSS...", Width = 320 };
        var nameBox = new TextBox { PlaceholderText = "שם (אופציונלי)", Width = 180 };
        var add = new Button { Content = "הוסף מקור", Style = Accent() };
        var status = new TextBlock { Opacity = 0.7 };
        add.Click += async (_, _) =>
        {
            var input = urlBox.Text.Trim();
            if (input.Length == 0) return;
            status.Text = "מזהה עדכונים...";
            var feedUrl = await _svc.DiscoverFeedUrlAsync(input);
            if (feedUrl == null) { status.Text = "לא נמצא עדכון RSS/Atom בכתובת הזו. נסה כתובת RSS ישירה."; return; }
            var name = nameBox.Text.Trim().Length > 0 ? nameBox.Text.Trim() : new Uri(feedUrl).Host;
            _svc.AddSource(name, feedUrl);
            urlBox.Text = ""; nameBox.Text = ""; status.Text = "נוסף! מרענן...";
            await _svc.RefreshAllAsync();
            RenderTab();
        };
        _content.Children.Add(Ui.Card(new StackPanel { Spacing = 8, Children = {
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { urlBox, nameBox, add } },
            status
        }}, "הוספת מקור (עם זיהוי אוטומטי)"));

        var panel = new StackPanel { Spacing = 6 };
        if (_svc.Sources.Count == 0) panel.Children.Add(new TextBlock { Text = "אין מקורות.", Opacity = 0.6 });
        foreach (var s in _svc.Sources.ToList()) panel.Children.Add(SourceRow(s));
        _content.Children.Add(Ui.Card(panel, "מקורות"));
    }

    private Border SourceRow(FeedSource s)
    {
        var sp = new StackPanel { Spacing = 6 };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var info = new StackPanel();
        info.Children.Add(new TextBlock { Text = s.Name, FontWeight = FontWeights.SemiBold });
        var health = s.LastError != null ? $"שגיאה: {s.LastError}" : (s.IsMuted ? "מושתק" : $"{s.ItemCount} ידיעות · {s.Category}");
        info.Children.Add(new TextBlock { Text = health, Opacity = 0.6, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(info, 0);
        var en = new ToggleSwitch { IsOn = s.Enabled, OnContent = "", OffContent = "", MinWidth = 0 };
        en.Toggled += (_, _) => { s.Enabled = en.IsOn; _svc.SaveSources(); };
        Grid.SetColumn(en, 1);
        head.Children.Add(info); head.Children.Add(en);
        sp.Children.Add(head);

        var catBox = new TextBox { Text = s.Category, Header = "קטגוריה", Width = 180 };
        catBox.TextChanged += (_, _) => { s.Category = catBox.Text; _svc.SaveSources(); };
        var hide = new Button { Content = s.Hidden ? "הצג" : "הסתר" };
        hide.Click += (_, _) => { s.Hidden = !s.Hidden; _svc.SaveSources(); RenderTab(); };
        var mute = new Button { Content = s.IsMuted ? "בטל השתקה" : "השתק לשעה" };
        mute.Click += (_, _) => { if (s.IsMuted) _svc.UnmuteSource(s); else _svc.MuteSource(s, TimeSpan.FromHours(1)); RenderTab(); };
        var del = new Button { Content = "מחק" };
        del.Click += (_, _) => { _svc.RemoveSource(s); RenderTab(); };
        var openSite = new Button { Content = "פתח אתר" };
        openSite.Click += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(string.IsNullOrEmpty(s.SiteUrl) ? s.Url : s.SiteUrl) { UseShellExecute = true }); } catch { } };
        sp.Children.Add(catBox);
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { hide, mute, openSite, del } });
        return Ui.Card(sp);
    }

    // ===================== ערוצים =====================
    private void Channels()
    {
        var nameBox = new TextBox { PlaceholderText = "שם ערוץ חדש", Width = 220 };
        var add = new Button { Content = "צור ערוץ", Style = Accent() };
        add.Click += (_, _) => { if (nameBox.Text.Trim().Length > 0) { _svc.Channels.Add(new FeedChannel { Name = nameBox.Text.Trim() }); _svc.SaveChannels(); nameBox.Text = ""; RenderTab(); } };
        _content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { nameBox, add } });

        if (_svc.Channels.Count == 0) _content.Children.Add(Ui.Card(new TextBlock { Text = "אין ערוצים אישיים. צור ערוץ המשלב מספר מקורות/קטגוריות/מילות מפתח.", Opacity = 0.7 }));
        foreach (var ch in _svc.Channels.ToList()) _content.Children.Add(ChannelCard(ch));
    }

    private Border ChannelCard(FeedChannel ch)
    {
        var sp = new StackPanel { Spacing = 8 };
        var name = new TextBox { Text = ch.Name, Header = "שם" };
        name.TextChanged += (_, _) => { ch.Name = name.Text; _svc.SaveChannels(); };
        sp.Children.Add(name);

        sp.Children.Add(new TextBlock { Text = "מקורות בערוץ:", Opacity = 0.7 });
        var srcPanel = new StackPanel { Spacing = 2 };
        foreach (var s in _svc.Sources)
        {
            var cb = new CheckBox { Content = s.Name, IsChecked = ch.SourceIds.Contains(s.Id) };
            cb.Checked += (_, _) => { if (!ch.SourceIds.Contains(s.Id)) ch.SourceIds.Add(s.Id); _svc.SaveChannels(); };
            cb.Unchecked += (_, _) => { ch.SourceIds.Remove(s.Id); _svc.SaveChannels(); };
            srcPanel.Children.Add(cb);
        }
        sp.Children.Add(srcPanel);

        var kw = new TextBox { Header = "מילות מפתח (מופרדות בפסיק)", Text = string.Join(", ", ch.Keywords) };
        kw.TextChanged += (_, _) => { ch.Keywords = kw.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(); _svc.SaveChannels(); };
        sp.Children.Add(kw);

        var del = new Button { Content = "מחק ערוץ" };
        del.Click += (_, _) => { _svc.Channels.Remove(ch); _svc.SaveChannels(); RenderTab(); };
        sp.Children.Add(del);
        return Ui.Card(sp);
    }

    // ===================== תצוגה =====================
    private void Display()
    {
        var set = _svc.Settings;

        // רענון
        var auto = new ToggleSwitch { Header = "רענון אוטומטי", IsOn = set.AutoRefresh };
        var interval = new NumberBox { Header = "כל כמה דקות", Value = set.RefreshMinutes, Minimum = 2, Maximum = 240, Width = 160, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        auto.Toggled += (_, _) => { set.AutoRefresh = auto.IsOn; _svc.SaveSettings(); _svc.StartAutoRefresh(); };
        interval.ValueChanged += (_, _) => { set.RefreshMinutes = (int)interval.Value; _svc.SaveSettings(); _svc.StartAutoRefresh(); };
        _content.Children.Add(Ui.Card(new StackPanel { Spacing = 10, Children = { auto, interval } }, "רענון"));

        // ווידג'טים
        var widBtn = new Button { Content = "פתח גלריית ווידג'טים" };
        widBtn.Click += (_, _) => { if (App.MainWindow is MainWindow mw) mw.NavigateToTool("widgets"); };
        _content.Children.Add(Ui.Card(new StackPanel { Spacing = 8, Children = {
            new TextBlock { Text = "הוסף לשולחן העבודה ווידג'טים של כותרות, מבזקים, מקור נבחר או העדכונים החשובים — דרך גלריית הווידג'טים.", Opacity = 0.8, TextWrapping = TextWrapping.Wrap },
            widBtn } }, "ווידג'טים על שולחן העבודה"));

        // חלונית צד
        var sideOn = new ToggleSwitch { Header = "חלונית צד צפה", IsOn = set.SidePanelEnabled };
        var edge = new ComboBox { Header = "צד", MinWidth = 140 };
        edge.Items.Add("ימין"); edge.Items.Add("שמאל"); edge.SelectedIndex = set.SidePanelEdge == "left" ? 1 : 0;
        edge.SelectionChanged += (_, _) => { set.SidePanelEdge = edge.SelectedIndex == 1 ? "left" : "right"; _svc.SaveSettings(); };
        sideOn.Toggled += (_, _) => { set.SidePanelEnabled = sideOn.IsOn; _svc.SaveSettings(); if (sideOn.IsOn) FeedSidePanel.Open(); else FeedSidePanel.Close(); };
        _content.Children.Add(Ui.Card(new StackPanel { Spacing = 10, Children = { sideOn, edge } }, "חלונית צד"));

        // מגש
        var tray = new ToggleSwitch { Header = "תצוגת עדכונים ממגש המערכת", IsOn = set.TrayFeedEnabled };
        tray.Toggled += (_, _) => { set.TrayFeedEnabled = tray.IsOn; _svc.SaveSettings(); };
        _content.Children.Add(Ui.Card(new StackPanel { Spacing = 8, Children = { tray, new TextBlock { Text = "לחיצה ימנית על אייקון WinX במגש ← \"עדכונים אחרונים\".", Opacity = 0.7, FontSize = 12 } } }, "מגש המערכת"));

        // התראות
        var notif = new ToggleSwitch { Header = "התראות Windows", IsOn = set.NotificationsEnabled };
        var allNew = new ToggleSwitch { Header = "התראה על כל ידיעה חדשה", IsOn = set.NotifyAllNew };
        var kw = new TextBox { Header = "התראות רק על מילות מפתח (מופרדות בפסיק)", Text = string.Join(", ", set.NotifyKeywords) };
        notif.Toggled += (_, _) => { set.NotificationsEnabled = notif.IsOn; _svc.SaveSettings(); };
        allNew.Toggled += (_, _) => { set.NotifyAllNew = allNew.IsOn; _svc.SaveSettings(); };
        kw.TextChanged += (_, _) => { set.NotifyKeywords = kw.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(); _svc.SaveSettings(); };
        _content.Children.Add(Ui.Card(new StackPanel { Spacing = 10, Children = { notif, allNew, kw } }, "התראות"));
    }

    // ===================== מתקדם =====================
    private void Advanced()
    {
        var set = _svc.Settings;
        var blocked = new TextBox { Header = "הסתר ידיעות המכילות מילים (מופרדות בפסיק)", Text = string.Join(", ", set.BlockedWords), AcceptsReturn = false };
        blocked.TextChanged += (_, _) => { set.BlockedWords = blocked.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(); _svc.SaveSettings(); };
        var merge = new ToggleSwitch { Header = "איחוד ידיעות כפולות", IsOn = set.MergeDuplicates };
        merge.Toggled += (_, _) => { set.MergeDuplicates = merge.IsOn; _svc.SaveSettings(); };
        _content.Children.Add(Ui.Card(new StackPanel { Spacing = 10, Children = { blocked, merge } }, "סינון"));

        // ייבוא/ייצוא
        var export = new Button { Content = "ייצא רשימת מקורות (OPML)" };
        export.Click += async (_, _) =>
        {
            var box = new TextBox { Text = _svc.ExportOpml(), AcceptsReturn = true, Height = 220, IsReadOnly = true, TextWrapping = TextWrapping.Wrap };
            var copy = new Button { Content = "העתק" }; copy.Click += (_, _) => Ui.CopyToClipboard(box.Text);
            await new ContentDialog { Title = "ייצוא OPML", Content = new StackPanel { Spacing = 8, Children = { box, copy } }, CloseButtonText = "סגור", XamlRoot = XamlRoot }.ShowAsync();
        };
        var import = new Button { Content = "ייבא OPML" };
        import.Click += async (_, _) =>
        {
            var box = new TextBox { PlaceholderText = "הדבק OPML...", AcceptsReturn = true, Height = 220, TextWrapping = TextWrapping.Wrap };
            var dlg = new ContentDialog { Title = "ייבוא OPML", Content = box, PrimaryButtonText = "ייבא", CloseButtonText = "ביטול", XamlRoot = XamlRoot };
            if (await dlg.ShowAsync() == ContentDialogResult.Primary) { int n = _svc.ImportOpml(box.Text); await Msg($"יובאו {n} מקורות."); RenderTab(); }
        };
        _content.Children.Add(Ui.Card(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { export, import } }, "ייבוא וייצוא"));

        // אזור / Widget Board רשמי
        _content.Children.Add(RegionCard());
    }

    private Border RegionCard()
    {
        var sp = new StackPanel { Spacing = 10 };
        sp.Children.Add(new TextBlock
        {
            Text = "שילוב ב-Widget Board הרשמי של Windows זמין רשמית רק באזורי EEA (האיחוד האירופי). WinX Live Feed פועל במלואו בלי זה. כאופציה ניסיונית, ניתן לשנות את הגדרת האזור של Windows ל-EEA כדי לבדוק אם הלוח הרשמי נפתח.",
            Opacity = 0.85, TextWrapping = TextWrapping.Wrap
        });
        var (iso, _) = RegionService.GetCurrent();
        var cur = new TextBlock { Text = $"אזור נוכחי: {(string.IsNullOrEmpty(iso) ? "לא ידוע" : iso)}", Opacity = 0.7, FontSize = 12 };
        sp.Children.Add(cur);

        var apply = new Button { Content = "שנה אזור ל-EEA (דורש אישור)" };
        apply.Click += async (_, _) =>
        {
            var warn = new TextBlock
            {
                Text = "פעולה זו תשנה את הגדרת המדינה/אזור של Windows לאירלנד (EEA).\n\n" +
                       "• זו הגדרת משתמש רגילה (כמו ב'הגדרות ← שעה ושפה ← אזור'), ואינה נוגעת בקבצי מערכת מוגנים.\n" +
                       "• עלולה להשפיע על חנות Windows, מטבע והגדרות אזוריות אחרות.\n" +
                       "• הערך הקודם מגובה, וניתן לשחזר בלחיצה.\n" +
                       "• ניסיוני: ייתכן שלא יפתח את ה-Widget Board בכל גרסת Windows, וייתכן שיידרש ניתוק/הפעלה מחדש.\n\n" +
                       "להמשיך?",
                TextWrapping = TextWrapping.Wrap
            };
            var dlg = new ContentDialog { Title = "שינוי אזור Windows", Content = warn, PrimaryButtonText = "כן, שנה", CloseButtonText = "ביטול", DefaultButton = ContentDialogButton.Close, XamlRoot = XamlRoot };
            if (await dlg.ShowAsync() == ContentDialogResult.Primary)
            {
                var ok = RegionService.SetEea();
                await Msg(ok ? "האזור שונה ל-EEA. ייתכן שיידרש ניתוק/הפעלה מחדש. ניתן לשחזר בכל עת." : "השינוי נכשל.");
                RenderTab();
            }
        };
        var revert = new Button { Content = "שחזר אזור קודם" };
        revert.Click += async (_, _) => { var ok = RegionService.Revert(); await Msg(ok ? "האזור הקודם שוחזר." : "אין גיבוי לשחזור."); RenderTab(); };
        sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { apply, revert } });
        return Ui.Card(sp, "Widget Board רשמי / אזור (ניסיוני)");
    }

    private System.Threading.Tasks.Task Msg(string m)
        => new ContentDialog { Title = "WinX", Content = new TextBlock { Text = m, TextWrapping = TextWrapping.Wrap }, CloseButtonText = "סגור", XamlRoot = XamlRoot }.ShowAsync().AsTask();
}
