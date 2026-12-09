using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Microsoft.UI.Xaml;

namespace Dighouse;

/// What a downloaded app needs on its first day, in the window: staying awake while it works, saying when work is done,
/// the line that says a newer version is out, and a way to report a problem (Basics.swift on the Mac).
public static class Basics
{
    /// A new GitHub issue in the person's browser, filled in with what helps and nothing private. They read it and send it.
    public static void ReportProblem(AppState app)
    {
        var details = new List<string>
        {
            $"Dighouse {Updates.Current} for Windows",
            ProblemReport.SystemLine(Environment.OSVersion.Version),
            $"Engine: Codex {(app.Setup.CodexVersion.Length == 0 ? "not found" : app.Setup.CodexVersion)}",
            $"Search model: {app.ModelName}",
            $"Second opinions: {app.SecondOpinionModels.FirstOrDefault() ?? "none"}",
        };
        if (app.Engine.Problem is { } problem) details.Add($"The engine says: {problem}");
        App.OpenPage(ProblemReport.Link(details));
    }
}

/// Keeps the PC from sleeping while a search, a timed session or second opinions run. The screen may still sleep.
public static class Awake
{
    [DllImport("kernel32.dll")]
    static extern uint SetThreadExecutionState(uint flags);
    const uint Continuous = 0x80000000, SystemRequired = 0x00000001;

    public static bool Holding { get; private set; }

    /// Called on the window's thread, which lives as long as the app, so the hold lasts until it is let go.
    public static void Set(bool working)
    {
        if (working == Holding) return;
        // Windows answers with the thread's state before the call, so letting go says whether the hold was there.
        var before = SetThreadExecutionState(working ? Continuous | SystemRequired : Continuous);
        Perf.Log($"awake {(working ? "held" : "let go")}, before 0x{before:X8}");
        Holding = working;
    }
}

/// Windows' own notifications, for Notify.Say in the core: one when work a person waits for is done, and only when
/// Dighouse is not in front. Pressing it brings the window forward.
public static class Notifications
{
    static bool registered;

    public static void Start()
    {
        try
        {
            AppNotificationManager.Default.NotificationInvoked += (_, _) => App.Window.DispatcherQueue.TryEnqueue(() => App.Window.Activate());
            AppNotificationManager.Default.Register();
            registered = true;
        }
        // A copy that is not installed may not be allowed to notify; it still notes in perf.log what it would have said.
        catch (Exception e) when (e is COMException or InvalidOperationException) { }
        Notify.Say = (title, body) => App.Window.DispatcherQueue.TryEnqueue(() =>
        {
            Perf.Log($"notice: {title}{(App.InFront ? " (not shown: Dighouse is in front)" : registered ? "" : " (not shown: this copy cannot notify)")}");
            if (App.InFront || !registered) return;
            try { AppNotificationManager.Default.Show(new AppNotificationBuilder().AddText(title).AddText(body).BuildNotification()); }
            catch (COMException) { }
        });
    }

    public static void Stop()
    {
        if (registered) try { AppNotificationManager.Default.Unregister(); } catch (COMException) { }
    }
}

/// The quiet line that says a newer version is out, on Home and in Settings.
public static class UpdateLine
{
    public static UIElement? Make()
    {
        if (Updates.Shared.Newer is not { } newer) return null;
        return Ui.H(8, Glyph.Make("arrow.down.circle", 12.5 * Theme.Scale, color: Theme.Tan),
            Ui.Text($"Dighouse {newer.version.TrimStart('v', 'V')} is out. You have {Updates.Current}.", 12.5, color: Theme.Dim),
            new PlainButton("What is new", 12.5, Theme.Tan, () => App.OpenPage(newer.page)).Named("What is new"),
            Updates.Shared.DownloadFolder is { } folder ? new PlainButton("Open download folder", 12.5, Theme.Tan, () => App.OpenPage(folder)) :
            newer.file is not null ? new PlainButton("Update now", 12.5, Theme.Tan, () => _ = Updates.Shared.Download()) { IsEnabled = !Updates.Shared.Downloading }.Named("Update now") : null);
    }
}
