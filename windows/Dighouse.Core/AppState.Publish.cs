using System.IO.Compression;
using System.Text.Json.Nodes;

namespace Dighouse;

/// Where publishing the open project stands. It shows as a panel on the project's overview, one step at a time.
public sealed record PublishStep(string Kind, string Text = "", IReadOnlyList<string>? Problems = null, string Name = "")
{
    public static PublishStep Checking => new("checking");
    public static PublishStep Working(string what) => new("working", what);
    public static PublishStep Blocked(IReadOnlyList<string> problems) => new("blocked", Problems: problems);
    public static PublishStep Confirm(string name) => new("confirm", Name: name);
    public static PublishStep Done(string what) => new("done", what);
    public static PublishStep Failed(string why) => new("failed", why);
    public bool Finished => Kind is "done" or "failed" or "blocked";
}

/// Sharing a project: a zip to hand to someone, and publishing it to a private GitHub repository. Both only on a
/// person's press, and neither takes private/ or data/, which hold the locations and the downloads.
public sealed partial class AppState
{
    (string path, PublishStep step)? publishing;
    public (string path, PublishStep step)? Publishing { get => publishing; set => Set(ref publishing, value); }

    /// git and GitHub's gh, where Windows keeps them: on the PATH, or in their usual folders.
    public static string? Git => Shell.OnPath("git") ?? Shell.Existing([@"C:\Program Files\Git\cmd\git.exe"]);

    /// git in a project folder, named safe for this one command, as the tools do (project.git_args): a drive that does
    /// not record who owns a folder makes git refuse it otherwise.
    static string[] InFolder(string root, params string[] args) => ["-c", $"safe.directory={Path.GetFullPath(root).Replace('\\', '/')}", "-C", root, .. args];
    static string? GithubTool => Shell.OnPath("gh") ?? Shell.Existing([@"C:\Program Files\GitHub CLI\gh.exe",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "GitHub CLI", "gh.exe")]);

    /// The project's last few changes in its history, newest first, and where it is published, if anywhere.
    public static async Task<(List<(string what, string when)> changes, string remote)> History(string root)
    {
        if (Git is not { } git) return ([], "");
        var log = await Shell.Run(git, InFolder(root, "log", "-5", "--format=%s%x1f%cr"));
        var changes = log.code == 0 ? log.output.Split('\n').Select(l => l.TrimEnd('\r').Split('\u001f', 2)).Where(p => p.Length == 2).Select(p => (p[0], p[1])).ToList() : [];
        var origin = await Shell.Run(git, InFolder(root, "remote", "get-url", "origin"));
        return (changes, origin.code == 0 ? origin.output.Trim() : "");
    }

    /// Save a project as a zip to hand to someone else: its records, notes, sources, reports and history, without the
    /// downloaded data or anything under private/. The research record is brought up to date first. Returns what
    /// happened in plain words.
    public async Task<string> ExportProject(ProjectRef project, string zip)
    {
        if (Engine.ToolsReady) { try { await Engine.CallTool("document_project", new JsonObject { ["project"] = project.Path }); } catch (EngineError) { } }
        var name = Path.GetFileName(project.Path.TrimEnd('/', '\\'));
        // A picture of the ground can be matched to a place, so pictures of finds not on any published record stay here.
        var unpublished = project.Path == Store.Current?.Path
            ? Store.Candidates.Where(c => c.Status is not ("already_published" or "modern" or "natural")).Select(c => c.Id).ToHashSet() : [];
        try
        {
            await Task.Run(() => Zip(project.Path, name, zip, unpublished));
            return $"Saved {Path.GetFileName(zip)}: records, notes, sources and reports, with no downloaded data and nothing from private/."
                + (unpublished.Count == 0 ? "" : $" Pictures of the {unpublished.Count} finds not on a published record were left out.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return $"Could not make the zip. {e.Message}"; }
    }

    /// The zip itself: every file under the project's folder but private/, data/ and the pictures held back.
    public static void Zip(string root, string name, string zip, IReadOnlySet<string> heldBack)
    {
        if (File.Exists(zip)) File.Delete(zip);
        using var archive = ZipFile.Open(zip, ZipArchiveMode.Create);
        foreach (var file in Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (relative.StartsWith("private/") || relative.StartsWith("data/") || relative.EndsWith(".DS_Store")) continue;
            if (relative.StartsWith("candidates/img/") && heldBack.Any(id => Path.GetFileName(relative).StartsWith(id + "-"))) continue;
            archive.CreateEntryFromFile(file, $"{name}/{relative}", CompressionLevel.Optimal);
        }
    }

    /// Open the project's overview, where publishing shows its panel, and start: from /publish or the sidebar.
    public void ShowPublishing()
    {
        if (Store.Current is null) return;
        Route = Route.Chat;
        if (Layout == PaneLayout.Workspace) Layout = PaneLayout.Split;
        if (Chat.Active is not null) Chat.NewChat();
        _ = BeginPublish();
    }

    /// Publish the open project to a private GitHub repository, only ever on the person's press. This checks that no
    /// location would leave this PC and then asks, in the overview's panel. A project already published just pushes.
    public async Task BeginPublish()
    {
        if (Store.Current is not { } project) return;
        var path = project.Path;
        Publishing = (path, PublishStep.Checking);
        void Step(PublishStep step) { if (Publishing?.path == path) Publishing = (path, step); }
        JsonObject? info = null;
        if (Engine.ToolsReady)
        {
            try
            {
                await Engine.CallTool("document_project", new JsonObject { ["project"] = path });
                info = Json.ParseObject(await Engine.CallTool("check_before_publishing", new JsonObject { ["project"] = path }));
            }
            catch (EngineError) { }
        }
        if (info is null) { Step(PublishStep.Failed("Dighouse could not check the project first. Try again once the engine is running.")); return; }
        var problems = info.Strs("problems");
        if (problems.Count > 0) { Step(PublishStep.Blocked(problems)); return; }
        if (info.Str("remote") is { Length: > 0 } && Git is { } git)
        {
            Step(PublishStep.Working("Sending the new history to GitHub"));
            var push = await Shell.Run(git, InFolder(path, "push", "-q", "origin", "HEAD"));
            Step(push.code == 0 ? PublishStep.Done("The new history is on GitHub. private/ and data/ stayed on this PC.") : PublishStep.Failed(push.output.Trim()));
            return;
        }
        if (GithubTool is not { } gh)
        {
            Step(PublishStep.Failed("Publishing needs GitHub's command-line tool, gh. Install it from cli.github.com, then run \"gh auth login\" in PowerShell once."));
            return;
        }
        // Signed in, and a name not already used on the account, so the confirmation names the repository it will make.
        var user = await Shell.Run(gh, ["api", "user", "--jq", ".login"]);
        var login = user.output.Trim();
        if (user.code != 0 || login.Length == 0 || login.Contains(' '))
        {
            Step(PublishStep.Failed("gh is not signed in to GitHub on this PC. Run \"gh auth login\" in PowerShell once, then press Publish again."));
            return;
        }
        var baseName = Path.GetFileName(path.TrimEnd('/', '\\'));
        var (name, n) = (baseName, 2);
        while (n < 50 && (await Shell.Run(gh, ["repo", "view", $"{login}/{name}", "--json", "name"])).code == 0) name = $"{baseName}-{n++}";
        Step(PublishStep.Confirm(name));
    }

    /// The person pressed Publish privately in the panel.
    public async Task ConfirmPublish()
    {
        if (Publishing is not var (path, step) || step.Kind != "confirm" || GithubTool is not { } gh) return;
        Publishing = (path, PublishStep.Working("Making the private repository"));
        var made = await Shell.Run(gh, ["repo", "create", step.Name, "--private", "--source", path, "--remote", "origin", "--push"], folder: path);
        if (Publishing?.path != path) return;
        Publishing = (path, made.code == 0 ? PublishStep.Done("Published privately. Only you can see it until you change that on GitHub.") : PublishStep.Failed(made.output.Trim()));
    }
}
