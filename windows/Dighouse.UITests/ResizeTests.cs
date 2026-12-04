using System.Drawing;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace Dighouse.UITests;

/// A window made narrow, short or wide keeps every screen whole: nothing runs under the window's own buttons, Decide's
/// Close and Skip stay on screen at the narrowest window, and a page at its top stays there.
public class ResizeTests
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr w);

    /// The window resized in points, as a person dragging its edge would leave it.
    static void Size(Running app, int width, int height)
    {
        var handle = app.Window.Properties.NativeWindowHandle.Value;
        var scale = GetDpiForWindow(handle) / 96.0;
        SetWindowPos(handle, IntPtr.Zero, 0, 0, (int)(width * scale), (int)(height * scale), 0x0004);
        Thread.Sleep(1500);
    }

    static bool Shown(AutomationElement e) { try { return !e.IsOffscreen && e.BoundingRectangle.Width > 0; } catch { return false; } }

    /// The top bar's own controls stay whole as the window narrows: the run's state gives way instead. They were cut
    /// short at the bar's end, the Decide count at 760 and the last layout button at 1280.
    [Fact]
    public void TheTopBarsControlsStayWholeAtEveryWidth()
    {
        using var app = new Running(null, "-onboarded", "YES", "-openProject", Running.FixtureProject("north-field"));
        Assert.True(app.Says("What was found", 30));
        Size(app, 1500, 940);
        var count = app.Names().First(n => n.Contains("need you"));
        var names = new[] { count, "Chat only", "Chat and workspace", "Workspace only" };
        // Read once the bar has finished drawing: a control read while it is drawn again has no width yet.
        var whole = new Dictionary<string, int>();
        FlaUI.Core.Tools.Retry.WhileFalse(() =>
        {
            whole = names.ToDictionary(n => n, n => { try { return app.Find(n, 2).BoundingRectangle.Width; } catch { return 0; } });
            return whole.Values.All(w => w > 0);
        }, TimeSpan.FromSeconds(10));
        Assert.True(whole.Values.All(w => w > 0), "The top bar's controls did not appear: " + string.Join(", ", whole.Select(kv => $"{kv.Key} {kv.Value}")));
        foreach (var (w, h) in new[] { (1280, 800), (1000, 700), (760, 600), (560, 520) })
        {
            Size(app, w, h);
            var minimize = app.Find("Minimize").BoundingRectangle;
            foreach (var name in names)
            {
                var box = app.Find(name).BoundingRectangle;
                Assert.True(Math.Abs(box.Width - whole[name]) <= 2 && box.Right <= minimize.Left,
                    $"At {w} by {h}, \"{name}\" is cut short or under the window's buttons: {box}, whole it is {whole[name]} wide, the buttons start at {minimize.Left}");
            }
        }
    }

    [Fact]
    public void DecideKeepsCloseSkipAndTheFindOnTheNarrowestWindow()
    {
        using var app = new Running(null, "-onboarded", "YES", "-openProject", Running.FixtureProject("north-field"));
        Assert.True(app.Says("What was found", 30));
        app.Press(app.Names().First(n => n.Contains("need you")), 10);
        Assert.True(app.Shows("Close Decide", 10));
        Size(app, 560, 520);
        var window = app.Window.BoundingRectangle;
        foreach (var name in new[] { "Close Decide", "Skip", "Show on the map" })
        {
            // The find's card scrolls on a short window, as a person would scroll it to the button.
            if (name == "Show on the map") app.ScrollTo(name);
            var e = app.Find(name);
            Assert.True(Shown(e) && window.Contains(e.BoundingRectangle), $"At 560 by 520, \"{name}\" is not inside the window: {e.BoundingRectangle} in {window}");
        }
    }

    [Fact]
    public void HomeStaysAtItsTopWhenTheWindowNarrows()
    {
        using var app = new Running(null, "-windowSize", "1300x820", "-onboarded", "YES");
        Assert.True(app.Shows("Message", 30));
        foreach (var (w, h) in new[] { (760, 600), (560, 520), (1000, 700) })
        {
            Size(app, w, h);
            var page = app.Window.FindAllDescendants(cf => cf.ByClassName("ScrollViewer")).FirstOrDefault(e => { try { return e.Patterns.Scroll.Pattern.VerticallyScrollable.Value; } catch { return false; } });
            var at = page?.Patterns.Scroll.Pattern.VerticalScrollPercent.Value ?? 0;
            Assert.True(at < 0.5, $"At {w} by {h}, Home opened {at:F0}% of the way down, past its heading");
        }
    }

    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Frame frame);
    [StructLayout(LayoutKind.Sequential)] struct Frame { public int Left, Top, Right, Bottom; }

    /// F11 fills the whole screen, over the taskbar, as the Mac's full screen hides the Dock; F11 again gives the
    /// window back where it was.
    [Fact]
    public void F11FillsTheScreenAndGivesTheWindowBack()
    {
        using var app = new Running(null, "-windowSize", "1000x700", "-onboarded", "YES");
        Assert.True(app.Shows("Message", 30));
        var handle = app.Window.Properties.NativeWindowHandle.Value;
        GetWindowRect(handle, out var before);
        app.Keys(null, FlaUI.Core.WindowsAPI.VirtualKeyShort.F11);
        Thread.Sleep(1500);
        GetWindowRect(handle, out var full);
        Assert.True(full.Left <= 0 && full.Top <= 0 && full.Right >= GetSystemMetrics(0) && full.Bottom >= GetSystemMetrics(1),
            $"F11 left the window at {full.Left},{full.Top} to {full.Right},{full.Bottom} on a screen {GetSystemMetrics(0)} by {GetSystemMetrics(1)}");
        app.Keys(null, FlaUI.Core.WindowsAPI.VirtualKeyShort.F11);
        Thread.Sleep(1500);
        GetWindowRect(handle, out var after);
        Assert.True(Math.Abs(after.Right - after.Left - (before.Right - before.Left)) <= 2 && Math.Abs(after.Bottom - after.Top - (before.Bottom - before.Top)) <= 2,
            $"F11 again gave back {after.Right - after.Left} by {after.Bottom - after.Top}, not {before.Right - before.Left} by {before.Bottom - before.Top}");
    }
}
