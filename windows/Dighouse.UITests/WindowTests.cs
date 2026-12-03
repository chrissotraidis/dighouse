using System.Drawing;
using System.Runtime.InteropServices;
using FlaUI.Core.Input;

namespace Dighouse.UITests;

/// The window with a mouse, as on the Mac: it moves when any empty part of the top bar is dragged, maximizes on a double
/// click there and restores on another, widens from its edge, and a button in the top bar answers a click. These use the
/// pointer itself, since pressing a button through UI Automation does not show a click a mouse would lose (FRAME_LOOP.md).
public class WindowTests
{
    [StructLayout(LayoutKind.Sequential)] struct Frame { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Frame frame);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, int data, UIntPtr extra);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);

    static Frame Now(IntPtr window) { GetWindowRect(window, out var frame); return frame; }

    static void Settle() => Thread.Sleep(700);

    static Point Middle(Rectangle r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    /// The pointer moved as a mouse moves it, so the window hears each step. Placing the cursor would tell it nothing.
    static void MoveTo(int x, int y)
    {
        mouse_event(0x8001, x * 65535 / (GetSystemMetrics(0) - 1), y * 65535 / (GetSystemMetrics(1) - 1), 0, UIntPtr.Zero);
        Thread.Sleep(30);
    }

    /// Press, wait a moment as a hand does, move in steps, let go.
    static void Drag(Point from, int byX, int byY)
    {
        MoveTo(from.X, from.Y);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(120);
        for (var step = 1; step <= 10; step++) MoveTo(from.X + byX * step / 10, from.Y + byY * step / 10);
        Thread.Sleep(80);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }

    [Fact]
    public void TheWindowMovesMaximizesAndResizesWithTheMouse()
    {
        // Small enough for the 1024 by 768 screen of a CI runner, wide enough to keep the sidebar.
        using var app = new Running(null, "-windowSize", "900x640", "-onboarded", "YES");
        var window = app.Window.Properties.NativeWindowHandle.Value;
        Assert.True(app.Shows("Show or hide the sidebar", 30));
        SetWindowPos(window, IntPtr.Zero, 20, 20, 0, 0, 0x0001 | 0x0004);   // keep the size and the order
        app.Window.SetForeground();
        Settle();

        // Beside the page's title, and short of the window's own buttons: both empty parts of the top bar, found again
        // each time, since the window moves.
        Point BesideTitle() { var b = app.Find("Show or hide the sidebar").BoundingRectangle; return new(b.Right + 150, b.Y + b.Height / 2); }
        Point NearRight() { var b = app.Find("Show or hide the sidebar").BoundingRectangle; return new(app.Find("Minimize").BoundingRectangle.Left - 40, b.Y + b.Height / 2); }

        foreach (var place in new Func<Point>[] { BesideTitle, NearRight })
        {
            var before = Now(window);
            var from = place();
            Drag(from, 60, 40);
            Settle();
            var after = Now(window);
            Assert.True(after.Left - before.Left is >= 55 and <= 65, $"dragged from {from}: the window was at {before.Left},{before.Top}-{before.Right},{before.Bottom} and is at {after.Left},{after.Top}; the sidebar button is at {app.Find("Show or hide the sidebar").BoundingRectangle}");
            Assert.InRange(after.Top - before.Top, 35, 45);
        }

        Mouse.DoubleClick(BesideTitle());
        Settle();
        Assert.True(IsZoomed(window));
        Mouse.DoubleClick(BesideTitle());
        Settle();
        Assert.False(IsZoomed(window));

        // Back in the corner, so the right edge is on a small screen.
        SetWindowPos(window, IntPtr.Zero, 20, 20, 0, 0, 0x0001 | 0x0004);
        Settle();
        var frame = Now(window);
        var edge = new Point(frame.Right - 3, (frame.Top + frame.Bottom) / 2);
        Drag(edge, 50, 0);
        Settle();
        Assert.InRange(Now(window).Right - frame.Right, 40, 60);

        // A click on the sidebar's button hides the sidebar, and another brings it back.
        Assert.True(app.Shows("Projects"));
        Mouse.Click(Middle(app.Find("Show or hide the sidebar").BoundingRectangle));
        Assert.True(app.Gone("Projects"));
        // The top bar is made again without the sidebar, and its button moves to the left.
        Settle();
        Mouse.Click(Middle(app.Find("Show or hide the sidebar").BoundingRectangle));
        Assert.True(app.Shows("Projects", 10));
    }
}
