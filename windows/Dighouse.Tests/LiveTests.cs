using System.Text.Json.Nodes;

namespace Dighouse.Tests;

/// A test against the real engine and the real data services. It downloads the engine (about 220 MB) and prepares the
/// tools, so it runs only when asked for:  $env:DIGHOUSE_LIVE = "1"; dotnet test --filter Category=Live
public sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("DIGHOUSE_LIVE") != "1") Skip = "Live: set DIGHOUSE_LIVE=1 to run it.";
    }
}

public class LiveTests
{
    /// W1's check: in an empty Dighouse folder, the app's own code installs the engine and uv, prepares the tools, starts
    /// the real engine, and a tool answers. Nobody is signed in there, and no model is asked anything.
    [LiveFact]
    [Trait("Category", "Live")]
    public async Task ANewPcSetsItselfUpAndAToolAnswers()
    {
        using var home = new Home();
        // DIGHOUSE_LIVE_HOME names a folder on a disk with room: the engine and the tools take about 1.3 GB.
        if (Environment.GetEnvironmentVariable("DIGHOUSE_LIVE_HOME") is { Length: > 0 } roomy)
        {
            Assert.False(Directory.Exists(roomy) && Directory.EnumerateFileSystemEntries(roomy).Any(), "The folder for the live test must be empty.");
            home.Set("DIGHOUSE_HOME", roomy);
            Settings.Shared = new Settings(Path.Combine(Paths.Support, "settings.json"));
        }
        home.Set("DIGHOUSE_TOOLS_DIR", Repo.Root);
        var setup = new Setup();

        await setup.InstallEngine();
        Assert.Null(setup.EngineProblem);
        Assert.True(File.Exists(Setup.InstalledEngine));
        Assert.StartsWith("codex-cli ", (await Shell.Run(Setup.InstalledEngine, ["--version"], Shell.CleanEnvironment())).output.Trim());

        await setup.InstallUv();
        Assert.Null(setup.UvProblem);
        Assert.True(File.Exists(Setup.InstalledUv));

        await setup.Detect();
        Assert.NotNull(setup.Codex);
        Assert.NotNull(setup.Uv);
        Assert.False(setup.ToolsReady);
        await setup.PrepareTools();
        Assert.Null(setup.ToolsProblem);
        Assert.True(setup.ToolsReady);
        Assert.True(new Setup().Restore());   // the next launch finds the tools ready

        var engine = new Engine();
        await engine.Start(Setup.InstalledEngine, setup.ToolsBinary, setup.Path, []);
        try
        {
            Assert.Null(engine.Problem);
            Assert.True(engine.Ready);
            Assert.Null(engine.Account);   // an empty home has no sign-in
            var found = await engine.CallTool("find_place", new JsonObject { ["query"] = "Poverty Point" });
            Assert.Contains("Poverty Point", found);
            Assert.Contains("United States", found);
            await engine.LoadConnections();
            Assert.Equal(68, engine.ToolCount);
        }
        finally { engine.Stop(); }
    }
}
