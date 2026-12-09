using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using Windows.System;

namespace Dighouse;

public partial class App : Application
{
    /// What the whole app is doing. Every screen reads it from here.
    public static AppState State { get; private set; } = null!;
    public static Window Window { get; private set; } = null!;

    /// How much of the top bar's right end the window's own buttons (minimise, maximise, close) take.
    public static double CaptionButtons { get; private set; } = 138;

    public App()
    {
        InitializeComponent();
        // An error nothing caught is written to crash.log in Dighouse's own folder, so a report can say what happened.
        UnhandledException += (_, e) => Crashed(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Crashed(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => Crashed(e.Exception);
    }

    public static string CrashLog => Path.Combine(Paths.Support, "crash.log");

    public static void Crashed(Exception? error)
    {
        if (error is null) return;
        try
        {
            Directory.CreateDirectory(Paths.Support);
            File.AppendAllText(CrashLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {error}\n\n");
        }
        catch (IOException) { }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Engine.Version = typeof(App).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : Engine.Version;
        Updates.Current = Engine.Version;
        State = new AppState();
        Window = new Window { Title = "Dighouse" };
        var root = new RootView();
        Window.Content = root;
        Chrome(root);
        Shortcuts(root);
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Look)) Theme.Look = Looks.Named(State.Look);
            if (e.PropertyName == nameof(AppState.TextSize)) Theme.SetScale(State.TextSize);
        };
        // Projects made outside the app (from Claude Code, or the tools in another harness) are listed when it comes forward.
        Window.Activated += (_, e) =>
        {
            InFront = e.WindowActivationState != WindowActivationState.Deactivated;
            if (InFront) State.Store.AdoptNew();
        };
        Window.Closed += (_, _) =>
        {
            KeepFrame();
            Awake.Set(false);
            Notifications.Stop();
            State.Claude.Close();
            State.Engine.Close();
        };
        Window.Activate();
        Notifications.Start();
        Perf.StartWatching(Window.DispatcherQueue);
        State.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(AppState.Route) or nameof(AppState.Tab) or nameof(AppState.Reviewing)) Perf.Label = State.Reviewing ? "Decide" : State.Route == Route.Chat && State.Store.Current is not null ? $"project {State.Tab}" : State.Route.ToString(); };
        // The PC stays awake while work runs, and a person who is elsewhere hears when second opinions are in, as on the
        // Mac: looked at every few seconds on the window's own thread. The timer is kept in a field: held only here, it
        // was collected and stopped, and the PC was never held awake.
        var awake = watcher = Window.DispatcherQueue.CreateTimer();
        awake.Interval = TimeSpan.FromSeconds(5);
        var opinionsLeft = 0;
        awake.Tick += (_, _) =>
        {
            Awake.Set(State.Working);
            var left = State.SecondOpinionsLeft;
            if (opinionsLeft > 0 && left == 0) Notify.Say("Second opinions are in", "Every find that was waiting has its second opinion.");
            opinionsLeft = left;
        };
        awake.Start();
        _ = State.Boot();
        _ = Updates.Shared.Check();
    }

    /// Whether the window is the one in front, so a notification is shown only to someone elsewhere.
    public static bool InFront { get; private set; } = true;

    /// The timer that keeps the PC awake while work runs and says when second opinions are in.
    static Microsoft.UI.Dispatching.DispatcherQueueTimer? watcher;

    // MARK: the window

    /// The page reaches to the top of the window, with the system's own buttons over its right end.
    static void Chrome(FrameworkElement root)
    {
        var window = Window.AppWindow;
        Window.ExtendsContentIntoTitleBar = true;
        window.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        window.TitleBar.ButtonBackgroundColor = Colors.Transparent;
        window.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        window.TitleBar.ButtonForegroundColor = Colors.White;
        window.TitleBar.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(40, 255, 255, 255);
        window.TitleBar.ButtonHoverForegroundColor = Colors.White;
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"))) window.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        Limits();
        RestoreFrame();
        // After any layout, since the top bar's controls move as it changes. Worked out once per turn of the dispatcher.
        var pending = false;
        root.LayoutUpdated += (_, _) =>
        {
            if (pending) return;
            pending = true;
            root.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => { pending = false; try { DragRegions(root); } catch (Exception e) { Crashed(e); throw; } });
        };
    }

    /// The top strip of the window that drags, in points: the top bar is 48 high, as are the window's own buttons. A strip
    /// from the left edge as high as those buttons did not drag at all (Windows 11, FRAME_LOOP.md), so it stops a point short.
    const double TopStrip = 47;
    static string draggedBefore = "";

    /// The window moves when it is dragged by the top bar or the top of the sidebar, anywhere but on a control, as on the
    /// Mac. A double click there maximizes it, and another restores it. On the welcome guide the whole top strip drags.
    static void DragRegions(FrameworkElement root)
    {
        if (root.XamlRoot is null || root.ActualWidth <= 0) return;
        var scale = root.XamlRoot.RasterizationScale;
        var window = Window.AppWindow;
        CaptionButtons = window.TitleBar.RightInset / scale;
        RectInt32 Rect(double x, double y, double w, double h) =>
            new((int)Math.Round(x * scale), (int)Math.Round(y * scale), (int)Math.Round(Math.Max(0, w) * scale), (int)Math.Round(Math.Max(0, h) * scale));
        var width = root.ActualWidth - CaptionButtons;
        var drag = new List<RectInt32>();
        if (!State.Onboarded || State.ShowWelcome) drag.Add(Rect(0, 0, width, TopStrip));
        else
        {
            var side = State.SidebarVisible && root.ActualWidth >= 860 ? Math.Clamp(State.SidebarWidth, 200, 420) : 0;
            if (side > 0) drag.Add(Rect(0, 0, side - 4, 40));
            // A sidebar over the page on a narrow window keeps its own clicks.
            var from = side == 0 && State.SidebarPeek ? 256 : side;
            drag.Add(Rect(from, 0, width - from, TopStrip));
        }
        // Every control in the strip, and anything open over it (a menu, a tip), still takes its clicks.
        var controls = new List<RectInt32>();
        void Keep(Windows.Foundation.Rect r) => controls.Add(Rect(r.X, r.Y, r.Width, r.Height));
        Controls(root, Keep);
        foreach (var popup in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot))
            if (popup.Child is FrameworkElement { ActualWidth: > 0 } child) Keep(Bounds(child));
        var regions = drag.SelectMany(band => Around(band, controls)).ToArray();
        var said = string.Join(";", regions.Select(r => $"{r.X},{r.Y},{r.Width},{r.Height}"));
        if (said == draggedBefore) return;
        draggedBefore = said;
        InputNonClientPointerSource.GetForWindowId(window.Id).SetRegionRects(NonClientRegionKind.Caption, regions);
    }

    /// A strip that drags, in pieces that run between the controls in it.
    static IEnumerable<RectInt32> Around(RectInt32 band, List<RectInt32> controls)
    {
        var x = band.X;
        var end = band.X + band.Width;
        foreach (var c in controls.Where(c => c.Y < band.Y + band.Height && c.Y + c.Height > band.Y && c.X < end && c.X + c.Width > band.X).OrderBy(c => c.X))
        {
            if (c.X > x) yield return new RectInt32(x, band.Y, c.X - x, band.Height);
            x = Math.Max(x, c.X + c.Width);
        }
        if (x < end) yield return new RectInt32(x, band.Y, end - x, band.Height);
    }

    static Windows.Foundation.Rect Bounds(FrameworkElement e) =>
        e.TransformToVisual(null).TransformBounds(new Windows.Foundation.Rect(0, 0, e.ActualWidth, e.ActualHeight));

    /// The buttons and boxes shown in the top strip. Only what reaches into the strip is looked into.
    static void Controls(DependencyObject parent, Action<Windows.Foundation.Rect> keep)
    {
        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            if (Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i) is not FrameworkElement e
                || e.Visibility != Visibility.Visible || e.ActualWidth <= 0 || e.ActualHeight <= 0) continue;
            var bounds = Bounds(e);
            if (bounds.Top >= TopStrip) continue;
            if (e is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase or TextBox or ComboBox) { if (e.IsHitTestVisible) keep(bounds); }
            else Controls(e, keep);
        }
    }

    /// The window reopens where it was closed, on any attached screen. A place on a screen no longer attached is left alone.
    static void RestoreFrame()
    {
        var window = Window.AppWindow;
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(Window)) / 96.0;
        // For checks: -windowSize 1440x900 sizes the window, in points as on the Mac.
        if (Settings.Shared.String("windowSize")?.Split('x').Select(n => double.TryParse(n, out var d) ? d : 0).ToArray() is { Length: 2 } asked && asked.All(n => n > 0))
        {
            window.MoveAndResize(new RectInt32(0, 0, (int)(asked[0] * scale), (int)(asked[1] * scale)));
            return;
        }
        var kept = Settings.Shared.Strings("windowFrame").Select(n => int.TryParse(n, out var i) ? i : 0).ToArray();
        if (kept.Length == 4 && kept[2] > 200 && kept[3] > 200)
        {
            var middle = new PointInt32(kept[0] + kept[2] / 2, kept[1] + kept[3] / 2);
            var screen = DisplayArea.GetFromPoint(middle, DisplayAreaFallback.None);
            if (screen is not null)
            {
                // A frame kept on a larger screen, or before a remote desktop's smaller one, is fitted to this screen.
                var fit = screen.WorkArea;
                var (width, height) = (Math.Min(kept[2], fit.Width), Math.Min(kept[3], fit.Height));
                window.MoveAndResize(new RectInt32(Math.Clamp(kept[0], fit.X, fit.X + fit.Width - width), Math.Clamp(kept[1], fit.Y, fit.Y + fit.Height - height), width, height));
                if (Settings.Shared.Bool("windowMaximized") && window.Presenter is OverlappedPresenter presenter) presenter.Maximize();
                return;
            }
        }
        // A first launch: the Mac's first size, 1380 by 880, or as much of the screen as there is.
        var area = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Primary).WorkArea;
        var (w, h) = ((int)Math.Min(1380 * scale, area.Width), (int)Math.Min(880 * scale, area.Height));
        window.MoveAndResize(new RectInt32(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h));
    }

    static void KeepFrame()
    {
        var window = Window.AppWindow;
        if (Settings.Shared.String("windowSize") is not null) return;   // a check's own size is not kept
        if (window.Presenter.Kind == AppWindowPresenterKind.FullScreen) return;   // the frame from before full screen is kept
        var maximized = window.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Maximized };
        Settings.Shared.Set("windowMaximized", maximized);
        if (maximized || window.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized }) return;
        Settings.Shared.Encode("windowFrame", new[] { window.Position.X, window.Position.Y, window.Size.Width, window.Size.Height }.Select(n => n.ToString()).ToArray());
    }

    [DllImport("user32.dll")]
    static extern uint GetDpiForWindow(IntPtr window);

    // The window is never smaller than 560 by 520 points, as on the Mac. Windows also stops a window being made larger
    // than the screen; a check that asks for a size (-windowSize 1440x900 on a small display) is let past that.
    delegate IntPtr Subclass(IntPtr window, uint message, IntPtr w, IntPtr l, IntPtr id, IntPtr data);
    static Subclass? limits;   // kept, so the system's pointer to it stays good

    [DllImport("comctl32.dll")]
    static extern bool SetWindowSubclass(IntPtr window, Subclass handler, IntPtr id, IntPtr data);

    [DllImport("comctl32.dll")]
    static extern IntPtr DefSubclassProc(IntPtr window, uint message, IntPtr w, IntPtr l);

    [StructLayout(LayoutKind.Sequential)]
    struct MinMax { public PointInt32 Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }

    static void Limits()
    {
        var handle = WinRT.Interop.WindowNative.GetWindowHandle(Window);
        limits = (window, message, w, l, _, _) =>
        {
            if (message == 0x0024)   // WM_GETMINMAXINFO
            {
                var scale = GetDpiForWindow(window) / 96.0;
                var info = Marshal.PtrToStructure<MinMax>(l);
                info.MinTrack = new PointInt32((int)(560 * scale), (int)(520 * scale));
                if (Settings.Shared.String("windowSize") is not null) info.MaxTrack = new PointInt32(16000, 16000);
                Marshal.StructureToPtr(info, l, false);
                return IntPtr.Zero;
            }
            return DefSubclassProc(window, message, w, l);
        };
        SetWindowSubclass(handle, limits, 1, IntPtr.Zero);
    }

    // MARK: the keyboard

    /// The Mac's ⌘ shortcuts, with Ctrl and the same letters.
    static void Shortcuts(FrameworkElement root)
    {
        void Add(VirtualKey key, Action action, VirtualKeyModifiers with = VirtualKeyModifiers.Control)
        {
            var shortcut = new KeyboardAccelerator { Key = key, Modifiers = with };
            shortcut.Invoked += (_, e) => { action(); e.Handled = true; };
            root.KeyboardAccelerators.Add(shortcut);
        }
        root.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        bool Ready() => State.Onboarded && !State.ShowWelcome;
        Add((VirtualKey)188, () => { if (Ready()) State.ToggleSettings(); });                       // Ctrl+,
        Add(VirtualKey.N, () => { if (Ready()) State.NewChat(); });
        Add(VirtualKey.N, () => { if (Ready()) State.StartProject(); }, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
        Add(VirtualKey.O, () => { if (Ready()) _ = ChooseProjectFolder(); });
        // Ctrl+. stops the run: a goal is paused, and the turn running now ends.
        Add((VirtualKey)190, () => { if (State.Chat.Active is { } id && State.Chat.Goals.Contains(id)) _ = State.Chat.StopGoal(); else if (State.Chat.Running) _ = State.Chat.Stop(); });
        Add((VirtualKey)191, () => { if (Ready() && SlashCommands.All.FirstOrDefault(c => c.Id == "help") is { } help) State.Perform(help, ""); });   // Ctrl+/
        Add(VirtualKey.K, () => { if (Ready()) State.Jumping = true; });
        Add(VirtualKey.F, () => { if (Ready()) State.FindingChat = true; }, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
        Add(VirtualKey.Number0, () => { if (Ready()) State.GoHome(); });
        Add(VirtualKey.T, () => { if (Ready()) State.Show(Route.Toolbox); });
        Add(VirtualKey.Number1, () => State.Layout = PaneLayout.Chat);
        Add(VirtualKey.Number2, () => State.Layout = PaneLayout.Split);
        Add(VirtualKey.Number3, () => State.Layout = PaneLayout.Workspace);
        // The Mac's menu items with these keys: Decide, the research record, and Export Project, which on Windows runs on
        // the project's Data tab, where it says how it went.
        Add(VirtualKey.R, () => { if (Ready() && State.Store.Candidates.Count > 0) State.OpenDecide(); });
        Add(VirtualKey.R, () => { if (Ready() && State.Store.Current is not null) State.ShowNotes("record"); }, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
        Add(VirtualKey.E, () => { if (Ready() && State.Store.Current is not null) { State.ShowData(); DataView.Export(); } }, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
        Add((VirtualKey)187, () => State.StepTextSize(1));                                          // Ctrl+= and Ctrl++
        Add(VirtualKey.Add, () => State.StepTextSize(1));
        Add((VirtualKey)189, () => State.StepTextSize(-1));                                         // Ctrl+−
        Add(VirtualKey.Subtract, () => State.StepTextSize(-1));
        Add(VirtualKey.S, () => State.SidebarVisible = !State.SidebarVisible, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu);
        // Full screen hides the taskbar, as the Mac's full screen (⌃⌘F, the green button) hides the Dock. F11 is
        // Windows' key for it, and pressed again it goes back to the window as it was.
        Add(VirtualKey.F11, ToggleFullScreen, VirtualKeyModifiers.None);
    }

    public static void ToggleFullScreen()
    {
        var window = Window.AppWindow;
        if (window.Presenter.Kind == AppWindowPresenterKind.FullScreen) window.SetPresenter(AppWindowPresenterKind.Overlapped);
        else { KeepFrame(); window.SetPresenter(AppWindowPresenterKind.FullScreen); }
    }

    // MARK: the system

    /// Show a folder in File Explorer.
    public static void Reveal(string folder)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = false }); } catch (System.ComponentModel.Win32Exception) { }
    }

    /// Show a file in File Explorer, selected in its folder.
    public static void RevealFile(string file)
    {
        if (Environment.GetEnvironmentVariable("DIGHOUSE_ENGINE") is not null) return;   // a check with the stand-in engine opens no windows
        try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + file.Replace('/', '\\') + "\"") { UseShellExecute = false }); } catch (System.ComponentModel.Win32Exception) { }
    }

    /// Choose a Dighouse project folder (one that contains PROJECT.md) and open it.
    public static async Task ChooseProjectFolder()
    {
        var picker = new Windows.Storage.Pickers.FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(Window));
        picker.FileTypeFilter.Add("*");
        if (await picker.PickSingleFolderAsync() is { } folder) State.OpenFolder(folder.Path);
    }

    /// Open a web page in the person's browser.
    public static void OpenPage(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { }
    }
}

/// The whole window: the welcome guide on a first run or when asked for, else the app.
public sealed class RootView : View
{
    protected override UIElement Build()
    {
        var app = App.State;
        Watch(app, nameof(AppState.Onboarded), nameof(AppState.ShowWelcome));
        return new Border { Background = Theme.Bg, Child = !app.Onboarded || app.ShowWelcome ? new WelcomeView() : new MainView() };
    }
}
