namespace Dighouse.Tests;

public class SetupTests
{
    [Fact]
    public async Task AClaudeOnlySetupIsRestored()
    {
        using var home = new Home();
        home.Set("DIGHOUSE_OWN_ENGINE", "1");
        home.Set("DIGHOUSE_ENGINE", "");
        home.Set("DIGHOUSE_CLAUDE", Repo.Python);
        home.Set("DIGHOUSE_TOOLS", Repo.Tools);
        await new Setup().Detect();
        var restored = new Setup();
        Assert.True(restored.Restore());
        Assert.Null(restored.Codex);
        Assert.Equal(Repo.Python, restored.Claude);
        Assert.True(restored.ToolsReady);
    }

    [Theory]
    [InlineData("codex-cli 0.172.0", "codex-cli 0.171.0-alpha.13.2", true)]
    [InlineData("codex-cli 0.167.0", "codex-cli 0.167.0-alpha.4", true)]    // a finished release is later than its alpha
    [InlineData("codex-cli 0.167.0-alpha.4", "codex-cli 0.167.0", false)]
    [InlineData("codex-cli 0.146.0", "codex-cli 0.167.0", false)]
    [InlineData("codex-cli 0.167.0", "codex-cli 0.167.0", false)]
    [InlineData("codex-cli 1.0", "", true)]
    public void TheNewerEngineWins(string a, string b, bool newer) => Assert.Equal(newer, Setup.Newer(a, b));

    [Fact]
    public async Task TheStandInEngineAndThisCheckoutsToolsAreFound()
    {
        using var home = new Home();
        home.Set("DIGHOUSE_ENGINE", Repo.StandIn);
        home.Set("DIGHOUSE_TOOLS_DIR", Repo.Root);
        var setup = new Setup();
        await setup.Detect();
        Assert.Equal(Repo.StandIn, setup.Codex);
        Assert.Equal(Repo.Root, setup.ToolsSource);
        Assert.Contains("lidar", setup.Skill);
        Assert.False(setup.ToolsReady);   // nothing is prepared in an empty home
        Assert.True(setup.Checked);
        // The next launch starts from what this one found.
        var next = new Setup();
        Assert.False(next.Restore());
        Assert.Equal(Repo.StandIn, next.Codex);
        Assert.EndsWith(@"tools-env\Scripts\dighouse-tools.exe", next.ToolsBinary);
    }
}
