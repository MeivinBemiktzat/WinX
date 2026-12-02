using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Helpers;

namespace WinX.Views;

// ==================== שינוי שם באצווה ====================
public sealed class BatchRenamePage : ToolPage
{
    protected override string ToolId => "rename";
    private readonly List<string> _files = new();
    private readonly TextBlock _count = new() { Opacity = 0.7 };
    private readonly StackPanel _preview = new() { Spacing = 2 };
    private readonly TextBox _pattern = new() { Text = "{name}", Header = "תבנית ({name}, {n}, {ext}, {date})", Width = 360 };
    private readonly TextBox _find = new() { Header = "מצא", Width = 170 };
    private readonly TextBox _replace = new() { Header = "החלף ב", Width = 170 };
    private readonly NumberBox _start = new() { Header = "התחל ממספר", Value = 1, Width = 150, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
    private readonly ComboBox _transform = new() { Header = "שינוי אותיות", MinWidth = 160 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("שינוי שם באצווה",
            "בחר קבצים, בחר תבנית מהירה או בנה כלל משלך, וראה תצוגה מקדימה חיה לפני הביצוע. אסימונים: {name} שם, {n} מספר, {nn}/{nnn} מספר עם אפסים, {ext} סיומת, {date} תאריך.",
            InfoBarSeverity.Informational));

        var pick = new Button { Content = "בחר קבצים" };
        pick.Click += async (_, _) =>
        {
            var files = await PickerHelper.PickFilesAsync();
            _files.Clear(); _files.AddRange(files.Select(f => f.Path));
            UpdatePreview();
        };
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { pick, _count } });

        // תבניות מהירות
        _transform.Items.Add("ללא"); _transform.Items.Add("אותיות קטנות"); _transform.Items.Add("אותיות גדולות"); _transform.Items.Add("רישיות בתחילת מילה");
        _transform.SelectedIndex = 0;
        _transform.SelectionChanged += (_, _) => UpdatePreview();

        var presets = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        presets.Children.Add(Preset("מספור 001", () => { _pattern.Text = "{nnn}"; _start.Value = 1; }));
        presets.Children.Add(Preset("שם + מספר", () => { _pattern.Text = "{name}_{nn}"; _start.Value = 1; }));
        presets.Children.Add(Preset("הוסף קידומת", () => _pattern.Text = "חדש_{name}"));
        presets.Children.Add(Preset("הוסף סיומת לשם", () => _pattern.Text = "{name}_גיבוי"));
        presets.Children.Add(Preset("החלף רווחים ב-_", () => { _find.Text = " "; _replace.Text = "_"; }));
        presets.Children.Add(Preset("איפוס", () => { _pattern.Text = "{name}"; _find.Text = ""; _replace.Text = ""; _transform.SelectedIndex = 0; }));

        _pattern.TextChanged += (_, _) => UpdatePreview();
        _find.TextChanged += (_, _) => UpdatePreview();
        _replace.TextChanged += (_, _) => UpdatePreview();
        _start.ValueChanged += (_, _) => UpdatePreview();

        var opts = new StackPanel { Spacing = 10 };
        opts.Children.Add(new TextBlock { Text = "תבניות מהירות:", Opacity = 0.7 });
        opts.Children.Add(presets);
        opts.Children.Add(_pattern);
        opts.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _find, _replace, _start, _transform } });
        root.Children.Add(Ui.Card(opts, "כללי שינוי"));

        root.Children.Add(Ui.Card(_preview, "תצוגה מקדימה (לפני  ←  אחרי)"));

        var apply = new Button { Content = "בצע שינוי שם" };
        apply.Click += async (_, _) => await Apply();
        root.Children.Add(apply);
    }

    private Button Preset(string label, Action apply)
    {
        var b = new Button { Content = label };
        b.Click += (_, _) => { apply(); UpdatePreview(); };
        return b;
    }

    private IEnumerable<(string from, string to)> ComputeNames()
    {
        int n = (int)_start.Value;
        foreach (var f in _files)
        {
            string dir = Path.GetDirectoryName(f) ?? "";
            string name = Path.GetFileNameWithoutExtension(f);
            string ext = Path.GetExtension(f).TrimStart('.');
            if (!string.IsNullOrEmpty(_find.Text)) name = name.Replace(_find.Text, _replace.Text ?? "");
            name = _transform.SelectedIndex switch
            {
                1 => name.ToLowerInvariant(),
                2 => name.ToUpperInvariant(),
                3 => System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name.ToLowerInvariant()),
                _ => name
            };
            string newName = _pattern.Text
                .Replace("{name}", name)
                .Replace("{nnn}", n.ToString("D3"))
                .Replace("{nn}", n.ToString("D2"))
                .Replace("{n}", n.ToString())
                .Replace("{ext}", ext)
                .Replace("{date}", DateTime.Now.ToString("yyyyMMdd"));
            if (!newName.Contains('.') && ext.Length > 0) newName += "." + ext;
            yield return (f, Path.Combine(dir, newName));
            n++;
        }
    }

    private void UpdatePreview()
    {
        _count.Text = $"{_files.Count} קבצים נבחרו";
        _preview.Children.Clear();
        foreach (var (from, to) in ComputeNames().Take(100))
            _preview.Children.Add(new TextBlock { Text = $"{Path.GetFileName(from)}  ←  {Path.GetFileName(to)}", FontSize = 12 });
        if (_files.Count == 0) _preview.Children.Add(new TextBlock { Text = "בחר קבצים כדי לראות תצוגה מקדימה.", Opacity = 0.6 });
    }

    private async System.Threading.Tasks.Task Apply()
    {
        int ok = 0, fail = 0;
        foreach (var (from, to) in ComputeNames().ToList())
        {
            try { if (from != to && !File.Exists(to)) { File.Move(from, to); ok++; } }
            catch { fail++; }
        }
        _files.Clear();
        await new ContentDialog { Title = "הושלם", Content = $"שונו {ok} קבצים. {(fail > 0 ? $"{fail} נכשלו." : "")}", CloseButtonText = "סגור", XamlRoot = this.XamlRoot }.ShowAsync();
        UpdatePreview();
    }
}

// ==================== פעולות אוטומטיות ====================
public sealed class AutomationPage : ToolPage
{
    protected override string ToolId => "automation";
    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("פעולות אוטומטיות",
            "בניית משימות מרובות-שלבים. WinX משתמש במתזמן המשימות המובנה של Windows כדי להריץ גיבויים ופקודות באופן מתוזמן.",
            InfoBarSeverity.Informational));

        // גיבוי תיקייה מתוזמן
        var srcBox = new TextBox { Header = "תיקיית מקור", Width = 360, IsReadOnly = true };
        var pickSrc = new Button { Content = "בחר", VerticalAlignment = VerticalAlignment.Bottom };
        pickSrc.Click += async (_, _) => { var f = await PickerHelper.PickFolderAsync(); if (f != null) srcBox.Text = f.Path; };
        var dstBox = new TextBox { Header = "תיקיית יעד", Width = 360, IsReadOnly = true };
        var pickDst = new Button { Content = "בחר", VerticalAlignment = VerticalAlignment.Bottom };
        pickDst.Click += async (_, _) => { var f = await PickerHelper.PickFolderAsync(); if (f != null) dstBox.Text = f.Path; };

        var runNow = new Button { Content = "העתק עכשיו", VerticalAlignment = VerticalAlignment.Bottom };
        var status = new TextBlock { Opacity = 0.75 };
        runNow.Click += (_, _) =>
        {
            try
            {
                if (Directory.Exists(srcBox.Text) && dstBox.Text.Length > 0)
                {
                    int c = CopyDir(srcBox.Text, dstBox.Text);
                    status.Text = $"הועתקו {c} קבצים.";
                }
                else status.Text = "בחר תיקיות מקור ויעד תקינות.";
            }
            catch (Exception ex) { status.Text = "שגיאה: " + ex.Message; }
        };

        var timeBox = new TextBox { Header = "שעה יומית (HH:mm)", Text = "22:00", Width = 150 };
        var schedule = new Button { Content = "תזמן גיבוי יומי", VerticalAlignment = VerticalAlignment.Bottom };
        schedule.Click += (_, _) =>
        {
            var cmd = $"robocopy \"{srcBox.Text}\" \"{dstBox.Text}\" /MIR";
            var tn = "WinX_DailyBackup";
            var args = $"/Create /F /SC DAILY /ST {timeBox.Text} /TN {tn} /TR \"cmd /c {cmd}\"";
            if (ElevationHelper.RunElevated("schtasks.exe", args)) status.Text = "המשימה נוצרה במתזמן המשימות.";
        };

        var card = new StackPanel { Spacing = 10 };
        card.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { srcBox, pickSrc } });
        card.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { dstBox, pickDst } });
        card.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { runNow, timeBox, schedule } });
        card.Children.Add(status);
        root.Children.Add(Ui.Card(card, "גיבוי תיקייה"));

        // הרצת פקודה
        var cmdBox = new TextBox { Header = "פקודה / נתיב להרצה", Width = 420 };
        var runCmd = new Button { Content = "הרץ", VerticalAlignment = VerticalAlignment.Bottom };
        runCmd.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(cmdBox.Text) { UseShellExecute = true }); } catch (Exception ex) { status.Text = ex.Message; } };
        root.Children.Add(Ui.Card(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { cmdBox, runCmd } }, "הרצת תוכנה/פקודה"));
    }

    private int CopyDir(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        int count = 0;
        foreach (var file in Directory.GetFiles(src))
        {
            File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true); count++;
        }
        foreach (var dir in Directory.GetDirectories(src))
            count += CopyDir(dir, Path.Combine(dst, Path.GetFileName(dir)));
        return count;
    }
}

// ==================== משגר מהיר ====================
public sealed class QuickLauncherPage : ToolPage
{
    protected override string ToolId => "launcher";
    private readonly TextBox _query = new() { PlaceholderText = "הקלד שם תוכנה, קובץ או פקודה...", FontSize = 16 };
    private readonly StackPanel _results = new() { Spacing = 4 };
    private List<(string name, string path)> _index = new();

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("משגר מהיר",
            "חיפוש והפעלה מהירה של תוכנות מותקנות. הקלד והקש Enter כדי להפעיל את התוצאה הראשונה.",
            InfoBarSeverity.Informational));
        _query.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) RunFirst(); };
        _query.TextChanged += (_, _) => Search();
        root.Children.Add(_query);
        root.Children.Add(Ui.Card(_results, "תוצאות"));
        BuildIndex();
    }

    private void BuildIndex()
    {
        _index = new();
        string[] dirs =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
        };
        foreach (var d in dirs)
        {
            if (!Directory.Exists(d)) continue;
            try
            {
                foreach (var lnk in Directory.EnumerateFiles(d, "*.lnk", SearchOption.AllDirectories))
                    _index.Add((Path.GetFileNameWithoutExtension(lnk), lnk));
            }
            catch { }
        }
        _index = _index.GroupBy(x => x.name).Select(g => g.First()).OrderBy(x => x.name).ToList();
    }

    private void Search()
    {
        _results.Children.Clear();
        var q = _query.Text?.Trim() ?? "";
        if (q.Length == 0) return;
        foreach (var (name, path) in _index.Where(x => x.name.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(12))
        {
            var b = new Button { Content = name, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Right };
            b.Click += (_, _) => Launch(path);
            _results.Children.Add(b);
        }
        // אפשרות להריץ כפקודה ישירה
        var direct = new Button { Content = $"הרץ \"{q}\" כפקודה", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Right };
        direct.Click += (_, _) => Launch(q);
        _results.Children.Add(direct);
    }

    private void RunFirst()
    {
        var q = _query.Text?.Trim() ?? "";
        var first = _index.FirstOrDefault(x => x.name.Contains(q, StringComparison.OrdinalIgnoreCase));
        if (first.path != null) Launch(first.path); else Launch(q);
    }

    private void Launch(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
    }
}

// ==================== תיקיות מיוחדות ====================
public sealed class SpecialFoldersPage : ToolPage
{
    protected override string ToolId => "folders";
    protected override void BuildContent(StackPanel root)
    {
        var folders = new (string, string)[]
        {
            ("AppData Roaming", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)),
            ("AppData Local", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
            ("Temp", Path.GetTempPath()),
            ("Startup", Environment.GetFolderPath(Environment.SpecialFolder.Startup)),
            ("תוכניות (Start Menu)", Environment.GetFolderPath(Environment.SpecialFolder.Programs)),
            ("שולחן עבודה", Environment.GetFolderPath(Environment.SpecialFolder.Desktop)),
            ("מסמכים", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
            ("הורדות", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")),
            ("System32", Environment.GetFolderPath(Environment.SpecialFolder.System)),
            ("Program Files", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)),
            ("Fonts", Environment.GetFolderPath(Environment.SpecialFolder.Fonts)),
            ("Hosts (etc)", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc")),
        };
        var panel = new StackPanel { Spacing = 6 };
        foreach (var (name, path) in folders)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel();
            t.Children.Add(new TextBlock { Text = name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            t.Children.Add(new TextBlock { Text = path, Opacity = 0.6, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(t, 0);
            var open = new Button { Content = "פתח" };
            open.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { } };
            Grid.SetColumn(open, 1);
            g.Children.Add(t); g.Children.Add(open);
            panel.Children.Add(g);
        }
        root.Children.Add(Ui.Card(panel, "גישה מהירה"));
    }
}
