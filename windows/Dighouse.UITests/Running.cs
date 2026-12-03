using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Dighouse.UITests;

/// The app, running for one test: in a home folder of its own, with the stand-in engine (scripts/fake_engine.py) and
/// this checkout's tools, so nothing is spent and nothing of the person's is touched.
public sealed class Running : IDisposable
{
    public static string Root { get; } = FindRoot();
    public string Home { get; }
    readonly Process process;
    readonly UIA3Automation automation = new();
    public Window Window { get; }

    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    // The tests count in the screen's own pixels, as the app does, so a picture holds the whole window on a scaled display.
    static Running() => SetProcessDpiAwarenessContext(-4);

    static string FindRoot([CallerFilePath] string here = "")
    {
        var dir = Path.GetDirectoryName(here)!;
        while (!File.Exists(Path.Combine(dir, "pyproject.toml"))) dir = Path.GetDirectoryName(dir) ?? throw new DirectoryNotFoundException("the repository");
        return dir;
    }

    static string Existing(params string[] candidates) => candidates.FirstOrDefault(File.Exists) ?? throw new FileNotFoundException("Not found: " + string.Join(" or ", candidates));

    /// The app as it was last built. DIGHOUSE_APP names another copy, such as an installed one.
    static string Exe => Environment.GetEnvironmentVariable("DIGHOUSE_APP") is { Length: > 0 } named ? named : Existing(
        Path.Combine(Root, "windows", "Dighouse.App", "bin", "Debug", "net10.0-windows10.0.19041.0", "win-x64", "Dighouse.exe"),
        Path.Combine(Root, "windows", "Dighouse.App", "bin", "Release", "net10.0-windows10.0.19041.0", "win-x64", "Dighouse.exe"));

    /// settings: what the app remembers from "before", as -key value pairs. A first run has none. "env:NAME=value"
    /// sets a variable for the app instead, such as a slower stand-in engine.
    public Running(string? home = null, params string[] arguments)
    {
        Home = home ?? Directory.CreateTempSubdirectory("dighouse-ui-").FullName;
        var python = Existing(Path.Combine(Root, ".venv", "Scripts", "python.exe"));
        var start = new ProcessStartInfo(Exe) { UseShellExecute = false };
        foreach (var a in arguments.Where(a => !a.StartsWith("env:"))) start.ArgumentList.Add(a);
        // A shell inside another app can carry that app's own settings; the app under test starts without them.
        foreach (var key in start.Environment.Keys.Where(k => k.StartsWith("CODEX_", StringComparison.OrdinalIgnoreCase)).ToList()) start.Environment.Remove(key);
        start.Environment["DIGHOUSE_HOME"] = Home;
        start.Environment["DIGHOUSE_ENGINE"] = $"\"{python}\" \"{Path.Combine(Root, "scripts", "fake_engine.py")}\"";
        start.Environment["DIGHOUSE_TOOLS_DIR"] = Root;
        start.Environment["DIGHOUSE_TOOLS"] = Existing(Path.Combine(Root, ".venv", "Scripts", "dighouse-tools.exe"));
        start.Environment["DIGHOUSE_FAKE_PAUSE"] = "0.02";
        foreach (var pair in arguments.Where(a => a.StartsWith("env:")).Select(a => a[4..].Split('=', 2))) start.Environment[pair[0]] = pair[1];
        process = Process.Start(start)!;
        Window = Retry.WhileNull(() =>
        {
            process.Refresh();
            return process.MainWindowHandle == IntPtr.Zero ? null : automation.FromHandle(process.MainWindowHandle).AsWindow();
        }, TimeSpan.FromSeconds(30)).Result ?? throw new TimeoutException("The Dighouse window did not open.");
    }

    /// The first thing on screen with this name, waited for.
    public AutomationElement Find(string name, double seconds = 20) =>
        Retry.WhileNull(() => Window.FindFirstDescendant(cf => cf.ByName(name)), TimeSpan.FromSeconds(seconds)).Result
        ?? throw new Xunit.Sdk.XunitException($"Nothing on screen is named \"{name}\". On screen: {string.Join(" | ", Names().Take(60))}");

    public bool Shows(string name, double seconds = 5) =>
        Retry.WhileNull(() => Window.FindFirstDescendant(cf => cf.ByName(name)), TimeSpan.FromSeconds(seconds)).Result is not null;

    /// Whether something named this has left the screen, waited for.
    public bool Gone(string name, double seconds = 10) =>
        Retry.WhileTrue(() => Window.FindFirstDescendant(cf => cf.ByName(name)) is not null, TimeSpan.FromSeconds(seconds)).Success;

    /// Whether some text on screen holds these words.
    public bool Says(string words, double seconds = 10) =>
        Retry.WhileFalse(() => Names().Any(n => n.Contains(words)), TimeSpan.FromSeconds(seconds)).Result;

    /// Every name on screen. A reading that times out while the window is busy counts as nothing yet, so the callers
    /// that wait look again until their own time is up.
    public List<string> Names()
    {
        try { return Window.FindAllDescendants().Select(e => { try { return e.Name ?? ""; } catch { return ""; } }).Where(n => n.Length > 0).ToList(); }
        catch (System.Runtime.InteropServices.COMException) { return []; }
        catch (TimeoutException) { return []; }
    }

    /// Press a button by its name, as Narrator's "activate" does. A button that is greyed out is waited for.
    public void Press(string name, double seconds = 30)
    {
        var deadline = DateTime.Now.AddSeconds(seconds);
        while (true)
        {
            var button = Find(name, seconds);
            try
            {
                if (button.IsEnabled) { button.Patterns.Invoke.Pattern.Invoke(); break; }
            }
            catch (Exception) when (DateTime.Now < deadline) { }   // the screen was drawn again under us; look once more
            if (DateTime.Now > deadline) throw new Xunit.Sdk.XunitException($"\"{name}\" stayed greyed out.");
            Thread.Sleep(200);
        }
        Thread.Sleep(300);
    }

    public bool Enabled(string name) => Find(name).IsEnabled;

    /// Scroll the page until something named this is on screen, as Narrator does when it reads down a page.
    public void ScrollTo(string name)
    {
        var found = Find(name);
        if (found.Patterns.ScrollItem.IsSupported) found.Patterns.ScrollItem.Pattern.ScrollIntoView();
        Thread.Sleep(400);
    }

    /// Put words in a text box, as Narrator's dictation does. A screen drawn again just then replaces the box, so the
    /// words are read back from the box on screen, and put in again if they did not stay.
    public void Type(string box, string words)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try { Find(box).Patterns.Value.Pattern.SetValue(words); } catch (System.Runtime.InteropServices.COMException) { }
            Thread.Sleep(300);
            try { if (Find(box).Patterns.Value.Pattern.Value.Value == words) return; } catch (System.Runtime.InteropServices.COMException) { }
        }
    }

    /// Press keys together, with the window in front and, when a box is named, the keyboard in that box.
    public void Keys(string? box, params FlaUI.Core.WindowsAPI.VirtualKeyShort[] keys)
    {
        Front();
        if (box is not null) Find(box).Focus();
        Thread.Sleep(200);
        FlaUI.Core.Input.Keyboard.TypeSimultaneously(keys);
        Thread.Sleep(400);
    }

    /// The window brought to the front. Just as a panel closes, UI Automation can fail to read the window for a moment
    /// on a slow machine, so it is asked again; a window that stays silent still fails.
    public void Front()
    {
        for (var attempt = 0; ; attempt++)
        {
            try { Window.SetForeground(); return; }
            catch (System.Runtime.InteropServices.COMException) when (attempt < 9) { Thread.Sleep(2000); }
        }
    }

    /// Drag the pointer across the window, or click when the two places are one. Places are fractions of the window:
    /// (0.5, 0.5) is its middle.
    public void Drag(double fromX, double fromY, double toX, double toY)
    {
        Front();
        Thread.Sleep(200);
        var r = Window.BoundingRectangle;
        var (a, b) = (new Point((int)(r.X + r.Width * fromX), (int)(r.Y + r.Height * fromY)), new Point((int)(r.X + r.Width * toX), (int)(r.Y + r.Height * toY)));
        if (a == b) FlaUI.Core.Input.Mouse.Click(a); else FlaUI.Core.Input.Mouse.Drag(a, b);
        Thread.Sleep(400);
    }

    /// Drag from beside something on screen: the drag starts so many pixels from its middle and goes so many further.
    /// With no distance to go, it is one click there.
    public void DragBeside(string name, int startX, int startY, int byX = 0, int byY = 0)
    {
        Front();
        Thread.Sleep(200);
        var r = Find(name).BoundingRectangle;
        var a = new Point(r.X + r.Width / 2 + startX, r.Y + r.Height / 2 + startY);
        if (byX == 0 && byY == 0) FlaUI.Core.Input.Mouse.Click(a); else FlaUI.Core.Input.Mouse.Drag(a, new Point(a.X + byX, a.Y + byY));
        Thread.Sleep(400);
    }

    /// A copy of the project both apps' tests read (tests/fixtures/shared/project), in a folder of this run's own.
    public static string FixtureProject(string name)
    {
        var from = Path.Combine(Root, "tests", "fixtures", "shared", "project");
        var to = Path.Combine(Directory.CreateTempSubdirectory("dighouse-ui-project-").FullName, name);
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(dir.Replace(from, to));
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(file, file.Replace(from, to));
        return to;
    }

    /// What the app has saved in its settings file.
    public string Settings => File.ReadAllText(Path.Combine(Home, "AppData", "Local", "Dighouse", "settings.json"));

    // MARK: pictures

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out RECT rect);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out RECT value, int size);

    /// Save a picture of the window to docs/windows/pictures, when DIGHOUSE_PICTURES=1 asks for the pictures to be made
    /// again. The window draws itself into the picture, so a window larger than the screen is caught whole.
    public void Picture(string name)
    {
        if (Environment.GetEnvironmentVariable("DIGHOUSE_PICTURES") != "1") return;
        Thread.Sleep(900);   // let a page finish arriving
        var handle = process.MainWindowHandle;
        GetWindowRect(handle, out var rect);
        using var whole = new Bitmap(rect.Right - rect.Left, rect.Bottom - rect.Top);
        using (var graphics = Graphics.FromImage(whole))
        {
            var dc = graphics.GetHdc();
            PrintWindow(handle, dc, 2);
            graphics.ReleaseHdc(dc);
        }
        // The window's rectangle includes an unseen border for resizing. The picture is cut to the part a person sees.
        var crop = new Rectangle(0, 0, whole.Width, whole.Height);
        if (DwmGetWindowAttribute(handle, 9, out var seen, 16) == 0)
            crop = Rectangle.Intersect(crop, new Rectangle(seen.Left - rect.Left, seen.Top - rect.Top, seen.Right - seen.Left, seen.Bottom - seen.Top));
        var folder = Path.Combine(Root, "docs", "windows", "pictures");
        Directory.CreateDirectory(folder);
        using var cut = whole.Clone(crop, whole.PixelFormat);
        cut.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
    }

    /// What a failing test can say about the app: whether it still runs, and what it wrote to crash.log.
    public string State()
    {
        process.Refresh();
        var state = process.HasExited ? $"The app had quit (exit code {process.ExitCode})." : process.Responding ? "The app was running." : "The app was running but not responding.";
        var log = Path.Combine(Home, "AppData", "Local", "Dighouse", "crash.log");
        if (!File.Exists(log)) return state + " No crash.log.";
        var text = File.ReadAllText(log);
        return state + " crash.log: " + text[..Math.Min(2000, text.Length)];
    }

    public void Dispose()
    {
        try { if (!process.HasExited) { process.CloseMainWindow(); if (!process.WaitForExit(4000)) process.Kill(entireProcessTree: true); } } catch (InvalidOperationException) { }
        automation.Dispose();
        process.Dispose();
    }
}
