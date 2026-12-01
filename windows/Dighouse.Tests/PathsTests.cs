namespace Dighouse.Tests;

public class PathsTests
{
    const string Config = """
        model = "anthropic/claude-opus"
        model_reasoning_effort = "high"
        notify = [ "C:\\Program Files\\x.exe", "turn-ended" ]
        model_catalog_json = "opencodex-catalog.json"
        openai_base_url = "http://127.0.0.1:10100/v1"

        [model_providers.router]
        base_url = "http://127.0.0.1:10100/v1"

        [mcp_servers.other]
        command = "other.exe"

        [plugins."documents@openai"]
        enabled = true

        [windows]
        sandbox = "elevated"

        [projects.'c:\users\a person\work']
        trust_level = "trusted"
        """;

    [Fact]
    public void TheEngineTakesOnlyHowModelsAreReachedFromThePersonsConfig()
    {
        var written = Paths.EngineConfig(Config, @"C:\Users\A Person\.codex");
        Assert.Contains("openai_base_url = \"http://127.0.0.1:10100/v1\"", written);
        Assert.Contains("[model_providers.router]", written);
        Assert.Contains("[plugins.\"documents@openai\"]", written);
        Assert.Contains("model_reasoning_effort", written);
        // Dighouse chooses the model, and takes none of Codex's own hooks, tool servers, projects or sandbox.
        foreach (var gone in new[] { "claude-opus", "notify", "mcp_servers", "other.exe", "[windows]", "elevated", "[projects", "trust_level" })
            Assert.DoesNotContain(gone, written);
        // A file named relative to ~/.codex is written in full, with its backslashes doubled as TOML asks.
        Assert.Contains(@"model_catalog_json = ""C:\\Users\\A Person\\.codex\\opencodex-catalog.json""", written);
    }

    [Fact]
    public void AFullPathIsLeftAsItIs()
    {
        Assert.Equal(@"model_catalog_json = ""D:\\lists\\models.json""", Paths.Anchored(@"model_catalog_json = ""D:\\lists\\models.json""", @"C:\x\.codex"));
        Assert.Equal("model_catalog_json = \"~/models.json\"", Paths.Anchored("model_catalog_json = \"~/models.json\"", @"C:\x\.codex"));
        Assert.Equal("openai_base_url = \"x\"", Paths.Anchored("openai_base_url = \"x\"", @"C:\x\.codex"));
    }

    [Fact]
    public void TheSignInRefreshedLastWinsOnBothSides()
    {
        using var home = new Home();
        var theirs = home.File(@".codex\auth.json", """{"last_refresh": "2026-11-27T03:13:29Z", "tokens": {"access_token": "old"}}""");
        Paths.PrepareCodexHome();
        var ours = Path.Combine(Paths.CodexHome, "auth.json");
        Assert.Equal(File.ReadAllText(theirs), File.ReadAllText(ours));

        // Dighouse's engine refreshes the sign-in: the person's Codex gets it at the next launch.
        File.WriteAllText(ours, """{"last_refresh": "2026-12-05T09:00:00Z", "tokens": {"access_token": "new"}}""");
        Paths.PrepareCodexHome();
        Assert.Contains("new", File.ReadAllText(theirs));

        // Codex refreshes it later: Dighouse gets that one.
        File.WriteAllText(theirs, """{"last_refresh": "2026-12-09T09:00:00Z", "tokens": {"access_token": "newest"}}""");
        Paths.PrepareCodexHome();
        Assert.Contains("newest", File.ReadAllText(ours));
    }

    [Fact]
    public void NothingIsMadeWhereThePersonHasNotSignedIn()
    {
        using var home = new Home();
        Paths.PrepareCodexHome();
        Assert.False(File.Exists(Path.Combine(Paths.CodexHome, "auth.json")));
        Assert.False(Directory.Exists(Path.Combine(home.Folder, ".codex")));
    }

    [Fact]
    public void DighousesFoldersAreInsideTheHomeItIsGiven()
    {
        using var home = new Home();
        Assert.Equal(Path.Combine(home.Folder, "AppData", "Local", "Dighouse"), Paths.Support);
        Assert.Equal(Path.Combine(home.Folder, "Dighouse"), Paths.ProjectsHome);
        Assert.Equal(Path.Combine(home.Folder, "GitHub"), Paths.GithubHome);
        Assert.Equal("There is no GitHub folder in your home folder.", Paths.GithubProblem);
        Assert.Equal(@"~\Dighouse\hill", Paths.Short(Path.Combine(home.Folder, "Dighouse", "hill")));
        Assert.Equal(@"D:\elsewhere", Paths.Short(@"D:\elsewhere"));
    }

    [Fact]
    public void ProjectsStayOutOfOneDrive()
    {
        using var home = new Home();
        var cloud = Path.Combine(home.Folder, "OneDrive");
        home.Set("OneDrive", cloud);
        Assert.True(Paths.InCloud(Path.Combine(cloud, "Documents", "Dighouse")));
        Assert.True(Paths.InCloud(cloud));
        Assert.False(Paths.InCloud(cloud + "-not"));
        Assert.False(Paths.InCloud(Path.Combine(home.Folder, "Dighouse")));
        // A projects folder chosen inside OneDrive is not used.
        Settings.Shared.Set("projectsHome", Path.Combine(cloud, "Documents", "Dighouse"));
        Assert.Equal(Path.Combine(home.Folder, "Dighouse"), Paths.ProjectsHome);
        Settings.Shared.Set("projectsHome", @"D:\Digs");
        Assert.Equal(@"D:\Digs", Paths.ProjectsHome);
        Settings.Shared.Set("githubHome", Path.Combine(cloud, "GitHub"));
        Assert.Equal("Your GitHub folder is kept in OneDrive, where files go offline, so projects can't go there.", Paths.GithubProblem);
    }
}
