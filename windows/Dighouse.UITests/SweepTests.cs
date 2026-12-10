using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.WindowsAPI;

namespace Dighouse.UITests;

/// Every button on the main screens answers a click of the mouse itself (READY_LOOP R1). Each screen is opened, each
/// enabled button on it is clicked with real mouse input, and the screen must change: what UI Automation reads, or what
/// is drawn. Pressing a button through UI Automation does not show a click a mouse would lose, which is how icon buttons
/// and the Decide count went unanswered on Windows while every other test passed. Buttons that delete, publish, report,
/// open a browser or a file picker, or start a run are left out; other tests press those.
public class SweepTests
{
    [StructLayout(LayoutKind.Sequential)] struct Frame { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Frame frame);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, int data, UIntPtr extra);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();

    /// Keys pressed together and let go in turn, as a hand does.
    static void Chord(Running app, params byte[] keys)
    {
        app.Front();
        Thread.Sleep(200);
        foreach (var k in keys) { keybd_event(k, 0, 0, UIntPtr.Zero); Thread.Sleep(30); }
        foreach (var k in keys.Reverse()) { keybd_event(k, 0, 2, UIntPtr.Zero); Thread.Sleep(30); }
        Thread.Sleep(400);
    }
    delegate bool EachWindow(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow each, IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);

    /// The app's visible windows other than its main one, and file pickers: Windows shows a picker from its own
    /// process, PickerHost, so a dialog a click opened is looked for there too.
    static List<IntPtr> Others(IntPtr main)
    {
        GetWindowThreadProcessId(main, out var process);
        var pickers = System.Diagnostics.Process.GetProcessesByName("PickerHost").Select(p => (uint)p.Id).ToHashSet();
        var found = new List<IntPtr>();
        EnumWindows((w, _) => { GetWindowThreadProcessId(w, out var p); if ((p == process || pickers.Contains(p)) && w != main && IsWindowVisible(w)) found.Add(w); return true; }, IntPtr.Zero);
        return found;
    }

    /// Never clicked by the sweep.
    static readonly Regex Left = new(
        @"^(Minimize|Maximize|Close|Restore|Attach)$|Delete|Remove|Clear|Publish|Move to|Report|Uninstall|GitHub|Discord|Get Claude Code|Sign in|Sign out|API key|" +
        @"Leave|…$|\.\.\.$|Open in Maps|in File Explorer|^Show$|^Choose|Export|Open in your browser|Add to Terminal|Open download folder|Update now|Restart|Stop|^Vertical|^Horizontal|" +
        @"Find and report|Only look|^Next|Find something|Start|Search this properly|Test it blind|second opinions|Ask the agent|Send|Open the welcome guide|" +
        @"Cahokia|Newark|Saxony|Huron|Serpent|Check GPT|^Check ");

    static void MoveTo(int x, int y)
    {
        mouse_event(0x8001, x * 65535 / (GetSystemMetrics(0) - 1), y * 65535 / (GetSystemMetrics(1) - 1), 0, UIntPtr.Zero);
        Thread.Sleep(30);
    }

    static void Click(Point p)
    {
        MoveTo(p.X, p.Y);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(60);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }

    /// The window drawn small and grey, to compare before and after a click.
    static byte[] Glance(IntPtr window)
    {
        GetWindowRect(window, out var f);
        using var whole = new Bitmap(Math.Max(1, f.Right - f.Left), Math.Max(1, f.Bottom - f.Top));
        using (var g = Graphics.FromImage(whole)) { var dc = g.GetHdc(); PrintWindow(window, dc, 2); g.ReleaseHdc(dc); }
        using var small = new Bitmap(whole, 192, 120);
        var grey = new byte[192 * 120];
        for (var y = 0; y < 120; y++)
            for (var x = 0; x < 192; x++) { var c = small.GetPixel(x, y); grey[y * 192 + x] = (byte)((c.R + c.G + c.B) / 3); }
        return grey;
    }

    static int Differ(byte[] a, byte[] b) => a.Zip(b).Count(p => Math.Abs(p.First - p.Second) > 14);

    /// What UI Automation reads on screen: each name, and its state where it has one ("chosen" on a switch's choice).
    static string Read(Running app)
    {
        try { return string.Join("|", app.Window.FindAllDescendants().Select(e => { try { return $"{e.Name}/{e.Properties.ItemStatus.ValueOrDefault}"; } catch { return ""; } })); }
        catch (COMException) { return ""; }
        catch (TimeoutException) { return ""; }
    }

    /// A name read from the screen; a part drawn again while it is read has none.
    static string NameOf(AutomationElement e) { try { return e.Name ?? ""; } catch (Exception) { return ""; } }

    record Target(string Name, Rectangle Box);

    /// Click every button that open() shows and keep() lets in; say which changed nothing.
    static List<string> Sweep(Running app, Action open, Func<Target, bool> keep)
    {
        var window = app.Window.Properties.NativeWindowHandle.Value;
        open();
        Thread.Sleep(800);
        var frame = app.Window.BoundingRectangle;
        var targets = app.Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
            .Select(b => { try { return b.IsOffscreen || !b.IsEnabled ? null : new Target(b.Name ?? "", b.BoundingRectangle); } catch { return null; } })
            .OfType<Target>()
            .Where(t => t.Name.Length > 0 && !Left.IsMatch(t.Name) && t.Box.Width > 0 && frame.Contains(t.Box) && keep(t))
            .DistinctBy(t => (t.Name, t.Box.X, t.Box.Y))
            .ToList();
        Assert.NotEmpty(targets);
        var away = new Point(frame.Right - 40, frame.Bottom - 40);
        var silent = new List<string>();
        var clicked = new List<string>();
        foreach (var t in targets)
        {
            // A button that changes nothing is clicked once more before it is called silent: a click that lands just as
            // a slow machine draws the screen again can be lost, and a dead button stays dead.
            var answered = false;
            for (var attempt = 0; attempt < 2 && !answered; attempt++)
            {
                app.Front();
                MoveTo(away.X, away.Y);
                Thread.Sleep(250);
                var (namesBefore, before, othersBefore) = (Read(app), Glance(window), Others(window));
                Click(new Point(t.Box.X + t.Box.Width / 2, t.Box.Y + t.Box.Height / 2));
                clicked.Add(t.Name);
                MoveTo(away.X, away.Y);
                Thread.Sleep(900);
                try
                {
                    // A window of its own (a file picker, a dialog) counts as an answer, and is closed again.
                    var opened = Others(window).Except(othersBefore).ToList();
                    foreach (var w in opened) PostMessage(w, 0x0010, IntPtr.Zero, IntPtr.Zero);
                    if (opened.Count > 0) Thread.Sleep(600);
                    answered = opened.Count > 0 || Read(app) != namesBefore || Differ(before, Glance(window)) > 20;
                    app.Keys(null, VirtualKeyShort.ESCAPE);
                }
                catch (Exception e) when (e is not Xunit.Sdk.XunitException)
                {
                    throw new Xunit.Sdk.XunitException($"After clicking \"{t.Name}\" at {t.Box} (screen {GetSystemMetrics(0)}x{GetSystemMetrics(1)}, window {frame}), the window stopped answering: " +
                        $"{e.Message} {app.State()} Clicked in turn: {string.Join(", ", clicked)}");
                }
                Return(app, open, t.Name);
            }
            if (!answered) silent.Add(t.Name);
        }
        return silent;
    }

    /// Back to the screen being swept. A click can leave something open that Escape does not close, so it is tried
    /// again from Home before the sweep gives up, naming the button clicked last.
    static void Return(Running app, Action open, string after)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { open(); return; }
            catch (Exception) when (attempt < 2)
            {
                app.Keys(null, VirtualKeyShort.ESCAPE);
                Thread.Sleep(500);
                try { app.Press("Home", 5); } catch (Exception) { }
            }
            catch (Exception e) { throw new Xunit.Sdk.XunitException($"After clicking \"{after}\", the screen could not be opened again: {e.Message[..Math.Min(200, e.Message.Length)]}"); }
        }
    }

    /// The size asked for, in points, made to fit the screen: a button past the screen's edge cannot be clicked (the
    /// mouse stops at the edge and clicks what is there). GitHub's Windows machines have a screen 1024 by 768.
    static string Fitting(int width, int height)
    {
        var scale = GetDpiForSystem() / 96.0;
        return $"{Math.Min(width, (int)(GetSystemMetrics(0) / scale))}x{Math.Min(height, (int)(GetSystemMetrics(1) / scale) - 8)}";
    }

    static Running App(out Rectangle page)
    {
        var app = new Running(null, "-windowSize", Fitting(1200, 760), "-onboarded", "YES", "-openProject", Running.FixtureProject("north-field"));
        Assert.True(app.Shows("Show or hide the sidebar", 30));
        Assert.True(app.Says("What was found", 30));
        // The page is right of the sidebar and below the top bar; the sidebar's button sits where both begin.
        var toggle = app.Find("Show or hide the sidebar").BoundingRectangle;
        var frame = app.Window.BoundingRectangle;
        page = Rectangle.FromLTRB(toggle.Left - 8, toggle.Bottom + 8, frame.Right, frame.Bottom);
        return app;
    }

    static void Open(Running app, params string[] path)
    {
        foreach (var name in path) app.Press(name, 8);
        Thread.Sleep(500);
    }

    [Fact]
    public void EveryButtonOnTheProjectAndItsTabsAnswersTheMouse()
    {
        using var app = App(out var page);
        var silent = new List<string>();
        foreach (var tab in new[] { "Map", "Records, 9", "Notes", "Sources, 5", "Data" })
            silent.AddRange(Sweep(app, () => Open(app, "Shared fixture", tab), t => page.Contains(t.Box) && t.Name != tab).Select(n => $"{tab}: {n}"));
        Assert.True(silent.Count == 0, "Clicked, and nothing changed: " + string.Join("; ", silent));
    }

    [Fact]
    public void EveryButtonOnHomeTheToolboxAndNewProjectAnswersTheMouse()
    {
        using var app = App(out var page);
        var silent = new List<string>();
        silent.AddRange(Sweep(app, () => Open(app, "Home"), t => page.Contains(t.Box)).Select(n => $"Home: {n}"));
        foreach (var tab in new[] { "Do something", "What it can read", "How a search works" })
            silent.AddRange(Sweep(app, () => Open(app, "Toolbox", tab), t => page.Contains(t.Box) && t.Name != tab).Select(n => $"Toolbox, {tab}: {n}"));
        silent.AddRange(Sweep(app, () => Open(app, "New project"), t => page.Contains(t.Box)).Select(n => $"New project: {n}"));
        Assert.True(silent.Count == 0, "Clicked, and nothing changed: " + string.Join("; ", silent));
    }

    [Fact]
    public void EveryButtonInSettingsAnswersTheMouse()
    {
        using var app = App(out var page);
        var silent = new List<string>();
        foreach (var part in new[] { "Account and models", "Data and keys", "How it looks", "Tools", "How it runs", "About" })
            silent.AddRange(Sweep(app, () => OpenSettings(app, part), t => page.Contains(t.Box) && t.Name != part).Select(n => $"Settings, {part}: {n}"));
        Assert.True(silent.Count == 0, "Clicked, and nothing changed: " + string.Join("; ", silent));
    }

    /// Settings' button goes back where you were when Settings is open (on the Mac too), so it is pressed only when not.
    static void OpenSettings(Running app, string part)
    {
        if (!app.Shows("Account and models", 1)) app.Press("Settings", 8);
        Open(app, part);
    }

    /// A click at the top of a window wider than the screen, with Decide open, once closed the app at once: Windows
    /// moved the window, Decide drew its find again, and the find's card was still held by the page before.
    [Fact]
    public void DecideSurvivesAClickAtTheTopOfAWindowWiderThanTheScreen()
    {
        var scale = GetDpiForSystem() / 96.0;
        using var app = new Running(null, "-windowSize", $"{(int)(GetSystemMetrics(0) / scale) + 300}x{Math.Min(900, (int)(GetSystemMetrics(1) / scale) - 8)}",
            "-onboarded", "YES", "-openProject", Running.FixtureProject("north-field"));
        Assert.True(app.Says("What was found", 30));
        Thread.Sleep(1500);
        var count = app.Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Button)).Select(NameOf).First(n => n.Contains("need you"));
        var frame = app.Window.BoundingRectangle;
        for (var round = 0; round < 3; round++)
        {
            app.Press(count, 10);
            Thread.Sleep(900);
            app.Front();
            var close = app.Find("Close Decide").BoundingRectangle;
            Click(new Point(close.X + close.Width / 2, close.Y + close.Height / 2));   // past the edge: the mouse stops there
            MoveTo(frame.Left + 300, frame.Bottom - 40);
            Thread.Sleep(3000);
            Assert.True(app.State().StartsWith("The app was running"), $"Round {round}: {app.State()}");
            app.Keys(null, VirtualKeyShort.ESCAPE);
            Thread.Sleep(500);
        }
    }

    [Fact]
    public void EveryButtonOfTheSidebarTheTopBarAndDecideAnswersTheMouse()
    {
        using var app = App(out var page);
        var silent = new List<string>();
        // The sidebar and the top bar, from the project; its own button is pressed by WindowTests.
        // The layout buttons are clicked too, and "Chat only" hides the tabs, so the way back sets the layout first.
        silent.AddRange(Sweep(app, () => Open(app, "Shared fixture", "Chat and workspace", "Map"), t => !page.Contains(t.Box) && t.Name != "Show or hide the sidebar" && t.Name != "Shared fixture")
            .Select(n => $"Sidebar and top bar: {n}"));
        // Decide, opened from the count in the top bar: only the buttons Decide brings.
        Open(app, "Shared fixture", "Map");
        var under = app.Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Button)).Select(NameOf).ToHashSet();
        silent.AddRange(Sweep(app, () => OpenDecide(app), t => !under.Contains(t.Name))
            .Select(n => $"Decide: {n}"));
        Assert.True(silent.Count == 0, "Clicked, and nothing changed: " + string.Join("; ", silent));
    }

    /// Decide, from the count in the project's top bar. The sweep presses decisions too, so the count is found by its
    /// words each time: "5 need you" becomes "4 need you".
    static void OpenDecide(Running app)
    {
        Open(app, "Shared fixture");
        var count = FlaUI.Core.Tools.Retry.WhileNull(() => app.Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Button)).Select(NameOf).FirstOrDefault(n => n.Contains("need you")),
            TimeSpan.FromSeconds(8)).Result ?? throw new Xunit.Sdk.XunitException("The project's top bar has no count of finds that need you.");
        app.Press(count, 8);
        Thread.Sleep(500);
    }
    /// The Mac's menu keys that Windows lists in /help: Ctrl+R opens Decide, Ctrl+Shift+R the research record, and
    /// Ctrl+Shift+E the export, on the project's Data tab. All three once did nothing on Windows.
    [Fact]
    public void TheMenuShortcutsListedOnWindowsWork()
    {
        using var app = App(out _);
        var window = app.Window.Properties.NativeWindowHandle.Value;
        Thread.Sleep(1500);   // the project's finds arrive just after its page
        // Keys go to the window in front, and Windows may not let a test bring it there: a click on plain words does.
        var words = app.Find("Which banks in the north field are built?").BoundingRectangle;
        Click(new Point(words.X + 20, words.Y + words.Height / 2));
        Thread.Sleep(300);
        Chord(app, 0x11, (byte)'R');   // Ctrl+R
        Assert.True(app.Shows("Needs you · 5", 10), "Ctrl+R did not open Decide. On screen: " + string.Join(" | ", app.Names().Take(45)));
        app.Keys(null, VirtualKeyShort.ESCAPE);
        Assert.True(app.Gone("Needs you · 5"));
        Chord(app, 0x11, 0x10, (byte)'R');   // Ctrl+Shift+R
        Assert.True(app.Says("RESEARCH", 10), "Ctrl+Shift+R did not open the research record");
        var before = Others(window);
        Chord(app, 0x11, 0x10, (byte)'E');   // Ctrl+Shift+E
        var dialog = Retry(() => Others(window).Except(before).ToList(), 10);
        Assert.NotEmpty(dialog);
        foreach (var w in dialog) PostMessage(w, 0x0010, IntPtr.Zero, IntPtr.Zero);
        // A modal picker owns focus and can hide the parent from UI Automation until it closes.
        Assert.True(app.Says("The project, to share", 10), "Ctrl+Shift+E did not leave the project on Data");
        Assert.True(app.Shows("Export project…"));
    }

    static List<IntPtr> Retry(Func<List<IntPtr>> look, double seconds)
    {
        var until = DateTime.Now.AddSeconds(seconds);
        while (true) { var found = look(); if (found.Count > 0 || DateTime.Now > until) return found; Thread.Sleep(300); }
    }
}
