using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using WinX.Models;
using WinX.Services;
using WinX.Views;

namespace WinX;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        this.InitializeComponent();
        Boot.Log("MainWindow: InitializeComponent done");
        Title = "WinX";

        // כל שלב עטוף בנפרד — כשל בשלב משני לא ימנע את פתיחת החלון.
        try { SetupCustomTitleBar(); } catch (Exception ex) { Boot.Log("titlebar failed: " + ex); }
        try { ThemeService.Instance.Attach(this); ThemeService.Instance.Apply(); } catch (Exception ex) { Boot.Log("theme failed: " + ex); }
        try
        {
            var s = SettingsService.Instance.Settings;
            AppWindow.Resize(new Windows.Graphics.SizeInt32((int)s.WindowWidth, (int)s.WindowHeight));
        }
        catch (Exception ex) { Boot.Log("resize failed: " + ex); }
        try { BuildNavigation(); } catch (Exception ex) { Boot.Log("nav failed: " + ex); }

        // ניווט ראשוני נדחה לאירוע Loaded (יציבות שכבת ה-WinRT).
        NavView.Loaded += OnShellLoaded;
        Boot.Log("MainWindow ctor done");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    private const uint WM_NCLBUTTONDOWN = 0xA1;
    private static readonly IntPtr HTCAPTION = new(2);

    private void SetupCustomTitleBar()
    {
        try
        {
            // הסרת שורת הכותרת וכפתורי המערכת — נצייר כפתורים משלנו בצד שמאל.
            if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p)
                p.SetBorderAndTitleBar(true, false);
        }
        catch (Exception ex) { Log.Error("Shell", ex); }

        DragRegion.PointerPressed += (s, e) =>
        {
            try
            {
                var pt = e.GetCurrentPoint((UIElement)s);
                if (!pt.Properties.IsLeftButtonPressed) return;
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                ReleaseCapture();
                SendMessage(hwnd, WM_NCLBUTTONDOWN, HTCAPTION, IntPtr.Zero);
            }
            catch { }
        };
        DragRegion.DoubleTapped += (_, _) => ToggleMaximize();
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => this.Close();
    private void MinBtn_Click(object sender, RoutedEventArgs e)
    {
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p) p.Minimize();
    }
    private void MaxBtn_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize()
    {
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p)
        {
            if (p.State == Microsoft.UI.Windowing.OverlappedPresenterState.Maximized)
            { p.Restore(); MaxGlyph.Glyph = ""; }
            else
            { p.Maximize(); MaxGlyph.Glyph = ""; }
        }
    }

    private bool _reallyExit;

    private void InitTrayAndHotkeys()
    {
        // כל שירות משני מבודד — כשל באחד לא פוגע באחרים ולא בחלון הראשי.
        IntPtr hwnd = IntPtr.Zero;
        try { hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this); } catch (Exception ex) { Boot.Log("hwnd failed: " + ex); }

        try { HotkeyService.Instance.Attach(hwnd); HotkeyService.Instance.Reload(); } catch (Exception ex) { Boot.Log("hotkeys failed: " + ex); }
        try
        {
            TrayService.Instance.Attach(hwnd);
            TrayService.Instance.OnOpenRequested = () => DispatcherQueue.TryEnqueue(ShowAndActivate);
            TrayService.Instance.OnExitRequested = () => DispatcherQueue.TryEnqueue(() => { _reallyExit = true; TrayService.Instance.Remove(); Application.Current.Exit(); });
            TrayService.Instance.OnFeedRequested = () => DispatcherQueue.TryEnqueue(Views.FeedSidePanel.Open);
        }
        catch (Exception ex) { Boot.Log("tray failed: " + ex); }
        try { AppWindow.Closing += OnAppWindowClosing; } catch (Exception ex) { Boot.Log("closing hook failed: " + ex); }
        try { Views.DockController.RestoreOnStartup(); } catch (Exception ex) { Boot.Log("dock restore failed: " + ex); }
        try { Views.WidgetController.RestoreAll(); } catch (Exception ex) { Boot.Log("widgets restore failed: " + ex); }
        try { Views.FeedToast.HookFeed(); } catch (Exception ex) { Boot.Log("toast hook failed: " + ex); }
        try { FeedService.Instance.StartAutoRefresh(); } catch (Exception ex) { Boot.Log("feed refresh failed: " + ex); }
        try { Views.FeedSidePanel.RestoreOnStartup(); } catch (Exception ex) { Boot.Log("sidepanel failed: " + ex); }
        Boot.Log("InitTrayAndHotkeys done");
    }

    private void OnAppWindowClosing(Microsoft.UI.Windowing.AppWindow sender,
        Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        // סגירה למגש: החלון מוסתר כדי שסביבות העבודה והקיצורים יישארו זמינים.
        if (!_reallyExit && SettingsService.Instance.Settings.CloseToTray)
        {
            args.Cancel = true;
            try { AppWindow.Hide(); } catch { }
        }
        else
        {
            try { TrayService.Instance.Remove(); } catch { }
        }
    }

    private void ShowAndActivate()
    {
        try { AppWindow.Show(); } catch { }
        Activate();
    }

    private bool _initialNavigationDone;

    private void OnShellLoaded(object sender, RoutedEventArgs e)
    {
        NavView.Loaded -= OnShellLoaded;
        if (_initialNavigationDone) return;
        _initialNavigationDone = true;

        Boot.Log("shell loaded");
        // מתזמנים לאחר סיום פעימת ה-layout הנוכחית ליתר ביטחון.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Normal, () =>
        {
            try { ShowPage(typeof(HomePage)); Boot.Log("home shown"); } catch (Exception ex) { Boot.Log("home failed: " + ex); }
            try { InitTrayAndHotkeys(); } catch (Exception ex) { Boot.Log("init services failed: " + ex); }
        });
    }

    private void ShowStartupError(Exception ex)
    {
        try
        {
            ContentHost.Content = new TextBlock
            {
                Text = "אירעה שגיאה בטעינת העמוד:\n" + ex.Message,
                Margin = new Thickness(24),
                TextWrapping = TextWrapping.Wrap
            };
        }
        catch { }
    }

    private void BuildNavigation()
    {
        NavView.MenuItems.Clear();

        // בית
        NavView.MenuItems.Add(new NavigationViewItem
        {
            Content = "בית",
            Tag = "__home",
            Icon = new FontIcon { Glyph = "" }
        });
        NavView.MenuItems.Add(new NavigationViewItemSeparator());

        var reg = ToolRegistry.Instance;
        foreach (var category in reg.Categories)
        {
            NavView.MenuItems.Add(new NavigationViewItemHeader { Content = category });
            foreach (var tool in reg.InCategory(category))
            {
                if (!SettingsService.Instance.IsModuleEnabled(tool.Id)) continue;
                var item = new NavigationViewItem
                {
                    Content = tool.Title,
                    Tag = tool.Id,
                    Icon = new FontIcon { Glyph = tool.Glyph }
                };
                ToolTipService.SetToolTip(item, tool.Description);
                NavView.MenuItems.Add(item);
            }
        }
    }

    // ניווט ישיר ללא Frame: יצירת מופע עמוד בקוד מנוהל (Activator) והצבתו
    // ב-ContentControl. גישה זו עוקפת את שכבת ה-WinRT של Frame.Navigate,
    // שקורסת (AccessViolation) בעת ניווט לעמודים שאינם רשומים ב-XAML type info
    // בבנייה self-contained/unpackaged.
    private readonly System.Collections.Generic.Stack<Type> _backStack = new();
    private Type? _currentPage;

    public void ShowPage(Type pageType, bool pushHistory = true)
    {
        try
        {
            if (pushHistory && _currentPage != null) _backStack.Push(_currentPage);
            _currentPage = pageType;
            ContentHost.Content = Activator.CreateInstance(pageType);
            NavView.IsBackEnabled = _backStack.Count > 0;
        }
        catch (Exception ex)
        {
            ShowStartupError(ex);
        }
    }

    public void NavigateToTool(string toolId)
    {
        var tool = ToolRegistry.Instance.ById(toolId);
        if (tool == null) return;
        SettingsService.Instance.PushRecent(toolId);
        ShowPage(tool.PageType);
        SelectNavItem(toolId);
    }

    private void SelectNavItem(string tag)
    {
        foreach (var mi in NavView.MenuItems.OfType<NavigationViewItem>())
        {
            if ((string?)mi.Tag == tag) { NavView.SelectedItem = mi; return; }
        }
    }

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.IsSettingsInvoked)
        {
            ShowPage(typeof(SettingsPage));
            return;
        }
        if (args.InvokedItemContainer?.Tag is not string tag) return;
        if (tag == "__home")
        {
            ShowPage(typeof(HomePage));
            return;
        }
        NavigateToTool(tag);
    }

    private void NavView_BackRequested(NavigationView sender, NavigationViewBackRequestedEventArgs args)
    {
        if (_backStack.Count > 0)
            ShowPage(_backStack.Pop(), pushHistory: false);
    }

    // ===== חיפוש מרכזי =====

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        var results = ToolRegistry.Instance.Search(sender.Text).Take(12).ToList();
        sender.ItemsSource = results;
        sender.DisplayMemberPath = nameof(ToolInfo.Title);
    }

    private void SearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is ToolInfo t) NavigateToTool(t.Id);
    }

    private void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is ToolInfo t) { NavigateToTool(t.Id); return; }
        var first = ToolRegistry.Instance.Search(args.QueryText).FirstOrDefault();
        if (first != null) NavigateToTool(first.Id);
    }
}
