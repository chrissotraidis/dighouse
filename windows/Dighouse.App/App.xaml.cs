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

    static void Crashed(Exception? error)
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
            State.Engine.Stop();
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
        root.Loaded += (_, _) => DragRegions(root);
        root.SizeChanged += (_, _) => DragRegions(root);
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.SidebarVisible) or nameof(AppState.SidebarWidth) or nameof(AppState.Route) or nameof(AppState.Onboarded) or nameof(AppState.ShowWelcome))
                root.DispatcherQueue.TryEnqueue(() => DragRegions(root));
        };
    }

    /// The window moves when it is dragged by the top of the sidebar or by the top bar, as on the Mac. The controls in the
    /// top bar are at its two ends, so the middle is the part that drags; on the welcome guide the whole top strip does.
    static void DragRegions(FrameworkElement root)
    {
        if (root.XamlRoot is null || root.ActualWidth <= 0) return;
        var scale = root.XamlRoot.RasterizationScale;
        var window = Window.AppWindow;
        CaptionButtons = window.TitleBar.RightInset / scale;
        RectInt32 Rect(double x, double y, double w, double h) => new((int)(x * scale), (int)(y * scale), (int)Math.Max(0, w * scale), (int)(h * scale));
        var regions = new List<RectInt32>();
        var guide = !State.Onboarded || State.ShowWelcome;
        var width = root.ActualWidth - CaptionButtons;
        if (guide) regions.Add(Rect(0, 0, width, 40));
        else
        {
            var side = State.SidebarVisible && root.ActualWidth >= 860 ? Math.Clamp(State.SidebarWidth, 200, 420) : 0;
            if (side > 0) regions.Add(Rect(0, 0, side - 4, 40));
            // Past the sidebar button and the title, short of the controls at the right end.
            regions.Add(Rect(side + 260, 0, Math.Max(0, width - side - 260 - 240), 48));
        }
        InputNonClientPointerSource.GetForWindowId(window.Id).SetRegionRects(NonClientRegionKind.Caption, regions.ToArray());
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
                window.MoveAndResize(new RectInt32(kept[0], kept[1], kept[2], kept[3]));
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
        Add((VirtualKey)187, () => State.StepTextSize(1));                                          // Ctrl+= and Ctrl++
        Add(VirtualKey.Add, () => State.StepTextSize(1));
        Add((VirtualKey)189, () => State.StepTextSize(-1));                                         // Ctrl+−
        Add(VirtualKey.Subtract, () => State.StepTextSize(-1));
        Add(VirtualKey.S, () => State.SidebarVisible = !State.SidebarVisible, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu);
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
