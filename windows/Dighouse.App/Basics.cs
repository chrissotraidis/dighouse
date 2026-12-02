using Microsoft.UI.Xaml;

namespace Dighouse;

/// What a downloaded app needs on its first day, in the window: the line that says a newer version is out, and a way
/// to report a problem (Basics.swift on the Mac). Staying awake and notifications come with W6 of the Windows loop.
public static class Basics
{
    /// A new GitHub issue in the person's browser, filled in with what helps and nothing private. They read it and send it.
    public static void ReportProblem(AppState app)
    {
        var details = new List<string>
        {
            $"Dighouse {Updates.Current} for Windows",
            System.Runtime.InteropServices.RuntimeInformation.OSDescription,
            $"Engine: Codex {(app.Setup.CodexVersion.Length == 0 ? "not found" : app.Setup.CodexVersion)}",
            $"Search model: {app.ModelName}",
            $"Second opinions: {app.SecondOpinionModels.FirstOrDefault() ?? "none"}",
        };
        if (app.Engine.Problem is { } problem) details.Add($"The engine says: {problem}");
        App.OpenPage(ProblemReport.Link(details));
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
            new PlainButton("What is new", 12.5, Theme.Tan, () => App.OpenPage(newer.page)).Named("What is new"));
    }
}
