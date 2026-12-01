using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinX.Helpers;
using WinX.Models;
using WinX.Services;

namespace WinX.Views;

public sealed class WorkspacesPage : ToolPage
{
    protected override string ToolId => "workspaces";
    private readonly WorkspaceService _svc = WorkspaceService.Instance;
    private readonly StackPanel _list = new() { Spacing = 10 };

    protected override void BuildContent(StackPanel root)
    {
        root.Children.Add(Ui.Info("סביבות עבודה מתקדמות",
            "בנה סביבות הכוללות תוכנות, כתובות, תיקיות, פקודות ומיקומי חלונות — והפעל הכול בלחיצה אחת, מקיצור דרך בשולחן העבודה או ממגש המערכת.",
            InfoBarSeverity.Informational));

        var nameBox = new TextBox { PlaceholderText = "שם סביבה חדשה", Width = 240 };
        var add = new Button { Content = "צור סביבה", Style = Accent() };
        add.Click += (_, _) =>
        {
            var n = nameBox.Text.Trim();
            if (n.Length == 0) n = "סביבה חדשה";
            _svc.Create(n); nameBox.Text = ""; Render();
        };
        var import = new Button { Content = "ייבוא מ-JSON" };
        import.Click += async (_, _) => await ImportDialog();
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { nameBox, add, import } });

        root.Children.Add(_list);
        Render();
    }

    private static Style? Accent()
        => Application.Current.Resources.TryGetValue("AccentButtonStyle", out var s) ? s as Style : null;

    private void Render()
    {
        _list.Children.Clear();
        if (_svc.Workspaces.Count == 0)
            _list.Children.Add(Ui.Card(new TextBlock { Text = "אין סביבות עדיין. צור אחת כדי להתחיל.", Opacity = 0.6 }));
        foreach (var w in _svc.Workspaces.ToList())
            _list.Children.Add(BuildWorkspaceCard(w));
    }

    private Expander BuildWorkspaceCard(Workspace w)
    {
        var headerIcon = new FontIcon { Glyph = w.IconGlyph, FontSize = 18 };
        var headerText = new TextBlock { Text = w.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var launch = new Button { Content = "הפעל", Style = Accent() };
        launch.Click += async (_, _) => await LaunchWs(w);
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { headerIcon, headerText } };

        var expander = new Expander
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Header = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } },
                Children = { WithCol(header, 0), WithCol(launch, 1) }
            },
            Content = BuildEditor(w)
        };
        return expander;
    }

    private static FrameworkElement WithCol(FrameworkElement e, int col) { Grid.SetColumn(e, col); return e; }

    private UIElement BuildEditor(Workspace w)
    {
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(4) };

        // --- פרטים כלליים ---
        var name = new TextBox { Header = "שם", Text = w.Name };
        name.TextChanged += (_, _) => { w.Name = name.Text; _svc.Save(); };
        var desc = new TextBox { Header = "תיאור", Text = w.Description };
        desc.TextChanged += (_, _) => { w.Description = desc.Text; _svc.Save(); };
        var glyph = new TextBox { Header = "קוד אייקון (Segoe Fluent)", Text = w.IconGlyph, Width = 200 };
        glyph.TextChanged += (_, _) => { w.IconGlyph = glyph.Text; _svc.Save(); };
        var hotkey = new TextBox { Header = "קיצור מקלדת (למשל Ctrl+Alt+1)", Text = w.Hotkey, Width = 220 };
        hotkey.TextChanged += (_, _) => { w.Hotkey = hotkey.Text; _svc.Save(); HotkeyService.Instance.Reload(); };
        panel.Children.Add(name);
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { glyph, hotkey } });
        panel.Children.Add(desc);

        // --- טפט ייחודי ---
        var wall = new TextBox { Header = "טפט ייחודי (אופציונלי)", Text = w.WallpaperPath, IsReadOnly = true, Width = 360 };
        var pickWall = new Button { Content = "בחר תמונה" };
        pickWall.Click += async (_, _) =>
        {
            var f = await PickerHelper.PickFilesAsync(".jpg", ".jpeg", ".png", ".bmp");
            if (f.Count > 0) { w.WallpaperPath = f[0].Path; wall.Text = w.WallpaperPath; _svc.Save(); }
        };
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Bottom, Children = { wall, pickWall } });

        // --- שלבים ---
        var stepsPanel = new StackPanel { Spacing = 8 };
        void RenderSteps()
        {
            stepsPanel.Children.Clear();
            if (w.Steps.Count == 0)
                stepsPanel.Children.Add(new TextBlock { Text = "אין שלבים. הוסף שלב ראשון.", Opacity = 0.6 });
            for (int i = 0; i < w.Steps.Count; i++)
                stepsPanel.Children.Add(BuildStepRow(w, w.Steps[i], RenderSteps));
        }
        RenderSteps();

        var addApp = StepAddBtn("+ תוכנה", StepKind.App, w, RenderSteps);
        var addUrl = StepAddBtn("+ כתובת", StepKind.Url, w, RenderSteps);
        var addFolder = StepAddBtn("+ תיקייה", StepKind.Folder, w, RenderSteps);
        var addCmd = StepAddBtn("+ פקודה", StepKind.Command, w, RenderSteps);
        var addDelay = StepAddBtn("+ השהיה", StepKind.Delay, w, RenderSteps);
        var addBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { addApp, addUrl, addFolder, addCmd, addDelay } };

        panel.Children.Add(Ui.Card(new StackPanel { Spacing = 8, Children = { stepsPanel, addBar } }, "שלבי ההפעלה (לפי הסדר)"));

        // --- התנהגות מעבר ותנאים ---
        var closeProcs = new TextBox { Header = "סגור תהליכים בהפעלה (מופרד בפסיקים)", Text = string.Join(", ", w.CloseProcesses), Width = 360 };
        closeProcs.TextChanged += (_, _) =>
        {
            w.CloseProcesses = closeProcs.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            _svc.Save();
        };
        var condCombo = new ComboBox { Header = "תנאי הפעלה", MinWidth = 160 };
        condCombo.Items.Add("ללא"); condCombo.Items.Add("בטווח שעות");
        condCombo.SelectedIndex = w.ConditionType == "time" ? 1 : 0;
        var condFrom = new TextBox { Header = "משעה", Text = w.ConditionFrom, Width = 90, PlaceholderText = "08:00" };
        var condTo = new TextBox { Header = "עד שעה", Text = w.ConditionTo, Width = 90, PlaceholderText = "18:00" };
        condCombo.SelectionChanged += (_, _) => { w.ConditionType = condCombo.SelectedIndex == 1 ? "time" : ""; _svc.Save(); };
        condFrom.TextChanged += (_, _) => { w.ConditionFrom = condFrom.Text; _svc.Save(); };
        condTo.TextChanged += (_, _) => { w.ConditionTo = condTo.Text; _svc.Save(); };
        panel.Children.Add(Ui.Card(new StackPanel { Spacing = 10, Children = {
            closeProcs,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Bottom, Children = { condCombo, condFrom, condTo } }
        }}, "התנהגות ותנאים"));

        // --- פעולות ---
        var shortcut = new Button { Content = "צור קיצור דרך בשולחן העבודה" };
        shortcut.Click += async (_, _) =>
        {
            var ok = _svc.CreateDesktopShortcut(w);
            await Msg(ok ? "קיצור הדרך נוצר בשולחן העבודה. לחיצה עליו תפעיל את הסביבה ישירות." : "יצירת קיצור הדרך נכשלה.");
        };
        var dup = new Button { Content = "שכפל" };
        dup.Click += (_, _) => { _svc.Duplicate(w); Render(); };
        var export = new Button { Content = "ייצא" };
        export.Click += async (_, _) => await ExportDialog(w);
        var del = new Button { Content = "מחק" };
        del.Click += async (_, _) =>
        {
            if (await Confirm($"למחוק את הסביבה '{w.Name}'?")) { _svc.Delete(w); Render(); }
        };
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { shortcut, dup, export, del } });

        return panel;
    }

    private Button StepAddBtn(string label, StepKind kind, Workspace w, Action rerender)
    {
        var b = new Button { Content = label };
        b.Click += (_, _) =>
        {
            w.Steps.Add(new WorkspaceStep { Kind = kind, DelayMs = kind == StepKind.Delay ? 1000 : 0 });
            _svc.Save(); rerender();
        };
        return b;
    }

    private Border BuildStepRow(Workspace w, WorkspaceStep step, Action rerender)
    {
        var sp = new StackPanel { Spacing = 8 };

        var kindText = new TextBlock { Text = KindLabel(step.Kind), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        var up = new Button { Content = new FontIcon { Glyph = "", FontSize = 12 } };
        up.Click += (_, _) => { int i = w.Steps.IndexOf(step); if (i > 0) { w.Steps.RemoveAt(i); w.Steps.Insert(i - 1, step); _svc.Save(); rerender(); } };
        var down = new Button { Content = new FontIcon { Glyph = "", FontSize = 12 } };
        down.Click += (_, _) => { int i = w.Steps.IndexOf(step); if (i < w.Steps.Count - 1) { w.Steps.RemoveAt(i); w.Steps.Insert(i + 1, step); _svc.Save(); rerender(); } };
        var rem = new Button { Content = new FontIcon { Glyph = "", FontSize = 12 } };
        rem.Click += (_, _) => { w.Steps.Remove(step); _svc.Save(); rerender(); };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(kindText, 0);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { up, down, rem } };
        Grid.SetColumn(btns, 1);
        head.Children.Add(kindText); head.Children.Add(btns);
        sp.Children.Add(head);

        if (step.Kind == StepKind.Delay)
        {
            var delay = new NumberBox { Header = "השהיה (מילישניות)", Value = step.DelayMs, Width = 200, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            delay.ValueChanged += (_, _) => { step.DelayMs = (int)delay.Value; _svc.Save(); };
            sp.Children.Add(delay);
        }
        else
        {
            var target = new TextBox { Header = TargetLabel(step.Kind), Text = step.Target };
            target.TextChanged += (_, _) => { step.Target = target.Text; _svc.Save(); };
            sp.Children.Add(target);

            if (step.Kind is StepKind.App or StepKind.Folder)
            {
                var pick = new Button { Content = step.Kind == StepKind.Folder ? "בחר תיקייה" : "בחר קובץ" };
                pick.Click += async (_, _) =>
                {
                    if (step.Kind == StepKind.Folder)
                    { var f = await PickerHelper.PickFolderAsync(); if (f != null) { step.Target = f.Path; target.Text = f.Path; _svc.Save(); } }
                    else
                    { var f = await PickerHelper.PickFilesAsync(".exe", ".lnk", ".bat", ".cmd"); if (f.Count > 0) { step.Target = f[0].Path; target.Text = f[0].Path; _svc.Save(); } }
                };
                sp.Children.Add(pick);
            }

            if (step.Kind == StepKind.App)
            {
                var args = new TextBox { Header = "פרמטרים", Text = step.Arguments };
                args.TextChanged += (_, _) => { step.Arguments = args.Text; _svc.Save(); };
                sp.Children.Add(args);

                // מיקום וגודל חלון
                var wx = NumBox("X", step.WinX, v => { step.WinX = v; _svc.Save(); });
                var wy = NumBox("Y", step.WinY, v => { step.WinY = v; _svc.Save(); });
                var ww = NumBox("רוחב", step.WinW, v => { step.WinW = v; _svc.Save(); });
                var wh = NumBox("גובה", step.WinH, v => { step.WinH = v; _svc.Save(); });
                sp.Children.Add(new TextBlock { Text = "מיקום וגודל חלון (‎-1 = ללא שינוי):", Opacity = 0.7, FontSize = 12 });
                sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { wx, wy, ww, wh } });
            }

            if (step.Kind == StepKind.Url)
            {
                var profile = new TextBox { Header = "פרופיל Chrome (אופציונלי, למשל Default / Profile 1)", Text = step.BrowserProfile, Width = 320 };
                profile.TextChanged += (_, _) => { step.BrowserProfile = profile.Text; _svc.Save(); };
                sp.Children.Add(profile);
            }

            if (step.Kind == StepKind.Command)
            {
                var shell = new ComboBox { Header = "סוג", MinWidth = 150 };
                shell.Items.Add("cmd"); shell.Items.Add("powershell");
                shell.SelectedIndex = step.Shell == "powershell" ? 1 : 0;
                shell.SelectionChanged += (_, _) => { step.Shell = shell.SelectedIndex == 1 ? "powershell" : "cmd"; _svc.Save(); };
                sp.Children.Add(shell);
            }

            var post = new NumberBox { Header = "השהיה אחרי השלב (מ\"ש)", Value = step.DelayMs, Width = 200, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            post.ValueChanged += (_, _) => { step.DelayMs = (int)post.Value; _svc.Save(); };
            sp.Children.Add(post);
        }

        return Ui.Card(sp);
    }

    private NumberBox NumBox(string header, int value, Action<int> onChange)
    {
        var nb = new NumberBox { Header = header, Value = value, Width = 110, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
        nb.ValueChanged += (_, _) => onChange(double.IsNaN(nb.Value) ? -1 : (int)nb.Value);
        return nb;
    }

    private static string KindLabel(StepKind k) => k switch
    {
        StepKind.App => "תוכנה", StepKind.Url => "כתובת אינטרנט", StepKind.Folder => "תיקייה",
        StepKind.Command => "פקודה", StepKind.Delay => "השהיה", _ => "שלב"
    };
    private static string TargetLabel(StepKind k) => k switch
    {
        StepKind.App => "נתיב לתוכנה", StepKind.Url => "כתובת URL", StepKind.Folder => "נתיב תיקייה",
        StepKind.Command => "טקסט הפקודה", _ => "יעד"
    };

    private async System.Threading.Tasks.Task LaunchWs(Workspace w)
    {
        if (!_svc.ConditionMet(w))
        {
            if (!await Confirm("התנאי להפעלת הסביבה אינו מתקיים כעת. להפעיל בכל זאת?")) return;
        }
        await _svc.LaunchAsync(w);
    }

    private async System.Threading.Tasks.Task ExportDialog(Workspace w)
    {
        var box = new TextBox { Text = _svc.Export(w), AcceptsReturn = true, Height = 260, TextWrapping = TextWrapping.Wrap, IsReadOnly = true };
        var copy = new Button { Content = "העתק ללוח" };
        copy.Click += (_, _) => Ui.CopyToClipboard(box.Text);
        var panel = new StackPanel { Spacing = 8, Children = { box, copy } };
        await new ContentDialog { Title = "ייצוא סביבה", Content = panel, CloseButtonText = "סגור", XamlRoot = XamlRoot }.ShowAsync();
    }

    private async System.Threading.Tasks.Task ImportDialog()
    {
        var box = new TextBox { PlaceholderText = "הדבק כאן JSON של סביבה...", AcceptsReturn = true, Height = 260, TextWrapping = TextWrapping.Wrap };
        var dlg = new ContentDialog { Title = "ייבוא סביבה", Content = box, PrimaryButtonText = "ייבא", CloseButtonText = "ביטול", XamlRoot = XamlRoot };
        if (await dlg.ShowAsync() == ContentDialogResult.Primary)
        {
            var w = _svc.Import(box.Text);
            if (w != null) Render(); else await Msg("ייבוא נכשל — ודא שה-JSON תקין.");
        }
    }

    private System.Threading.Tasks.Task Msg(string m)
        => new ContentDialog { Title = "WinX", Content = m, CloseButtonText = "סגור", XamlRoot = XamlRoot }.ShowAsync().AsTask();

    private async System.Threading.Tasks.Task<bool> Confirm(string m)
    {
        var dlg = new ContentDialog { Title = "אישור", Content = m, PrimaryButtonText = "כן", CloseButtonText = "לא", XamlRoot = XamlRoot };
        return await dlg.ShowAsync() == ContentDialogResult.Primary;
    }
}
