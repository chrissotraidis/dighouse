namespace Dighouse.UITests;

public class WelcomeTests
{
    [Fact]
    public void ClaudeOnlyWelcomeAndChatShowUsageDuringTheTurn()
    {
        var home = Directory.CreateTempSubdirectory("dighouse-claude-ui-").FullName;
        var cli = Path.Combine(home, "fixture.py");
        var python = Path.Combine(Running.Root, ".venv", "Scripts", "python.exe");
        File.WriteAllText(cli, """
            import json, os, pathlib, sys, time
            args = sys.argv[1:]
            if args == ["--version"]:
                print("Claude Code fixture")
            elif args == ["auth", "status", "--json"]:
                print(json.dumps({"loggedIn": True, "authMethod": "claude.ai"}))
            elif "--print" in args:
                assert json.loads(input())["message"]["role"] == "user"
                print(json.dumps({"type": "rate_limit_event", "rate_limit_info": {"utilization": 0.25}}), flush=True)
                finish = pathlib.Path(os.environ["DIGHOUSE_HOME"]) / "finish"
                for _ in range(400):
                    if finish.exists(): break
                    time.sleep(0.1)
                print(json.dumps({"type": "result", "result": "Claude fixture answered",
                                  "usage": {"input_tokens": 20, "output_tokens": 4}, "modelUsage": {"haiku": {"contextWindow": 200}}}))
            else:
                sys.exit(1)
            """);
        string[] cliEnv = ["env:DIGHOUSE_ENGINE=", "env:DIGHOUSE_OWN_ENGINE=1", $"env:DIGHOUSE_CLAUDE=\"{python}\" \"{cli}\""];
        using (var app = new Running(home, cliEnv))
        {
            app.Press("Get started");
            Assert.True(app.Says("Signed in to Claude Code.", 30));
            app.Press("Continue");
            app.Press("Skip for now");
            app.Type("Message", "Check the project");
            app.Press("Send");
            try { Assert.True(app.Says("75% of your Claude usage window is left", 20)); }
            finally { File.WriteAllText(Path.Combine(home, "finish"), ""); }
            Assert.True(app.Says("Claude fixture answered", 20));
            Assert.True(app.Shows("Chat 12% full"));
            using var settings = System.Text.Json.JsonDocument.Parse(app.Settings);
            Assert.Equal("", settings.RootElement.GetProperty("setupFound").GetProperty("codex").GetString());
            app.Press("Home");
            app.Press("Cahokia");
            app.Press("Create project");
            Assert.True(app.Shows("Records", 60));
            Assert.True(File.Exists(Path.Combine(home, "Dighouse", "cahokia", "PROJECT.md")));
        }

        var project = Running.FixtureProject("north-field");
        using var reopened = new Running(home, [..cliEnv, "-windowSize", "1440x900", "-openProject", project]);
        Assert.True(reopened.Says("What was found", 30));
        reopened.Press("Map");
        Assert.True(reopened.Shows("C-001"));
        reopened.Press("Records, 9");
        Assert.True(reopened.Says("candidates/C-001.md"));
        reopened.Press("Data");
        Assert.True(reopened.Says("Drop a ground model"));
        reopened.Press(reopened.Names().First(n => n.Contains("need you")));
        Assert.True(reopened.Shows("Close Decide"));
    }

    /// A first run: the guide shows, the app finds its engine and tools, a model is ready, and the guide ends on Home.
    [Theory]
    [InlineData("1440x900")]
    [InlineData("1280x800")]
    public void TheGuideEndsOnHome(string size)
    {
        using var app = new Running(null, "-windowSize", size);
        var tag = size.Split('x')[0];
        Assert.True(app.Shows("Step 1, Welcome"));
        Assert.True(app.Says("Open archaeology on your PC."));
        Assert.True(app.Shows("Treetops and Bare ground of the same place"));
        Assert.False(app.Enabled("Step 3, First search"));   // not before a model is ready
        app.Picture($"welcome-1-earth-{tag}");

        app.Press("Get started");
        Assert.True(app.Says("68 tools that fetch lidar, check finds and keep records."));
        Assert.True(app.Says("Signed in as person@example.org.", 30));
        Assert.True(app.Shows("Step 1, The agent harness: done"));
        Assert.True(app.Shows("Step 2, The archaeology tools: done"));
        Assert.True(app.Shows("Step 3, A model to think with: done"));
        app.Picture($"welcome-2-earth-{tag}");

        app.Press("Continue");
        Assert.True(app.Shows("The guided first search"));
        Assert.True(app.Shows("Find something"));
        Assert.True(app.Shows("Pick a place"));
        app.Picture($"welcome-3-earth-{tag}");

        app.Press("Skip for now");
        Assert.True(app.Shows("Dighouse, go to Home"));
        Assert.True(app.Shows("New chat"));
        Assert.True(app.Says("No projects yet. Start one from Home."));
        Assert.Contains("\"onboarded\": true", app.Settings);
        app.Picture($"home-earth-{tag}");
    }

    /// The three looks and the five text sizes change the window in place and are kept for the next launch.
    [Fact]
    public void LooksAndTextSizesAreChosenInSettings()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES");
        app.Press("Settings");
        // Settings opens on the account: who is signed in, and the models that search and check.
        Assert.True(app.Says("Signed in as person@example.org"));
        Assert.True(app.Says("Runs on Codex. Must read images to look at tiles."));
        Assert.True(app.Says("Sees each find on its own, without the agent's verdict."));
        app.Picture("settings-account-1440");
        app.Press("Data and keys");
        Assert.True(app.Says("Locations never leave this PC"));
        Assert.True(app.Says("Projects folder"));
        app.Press("About");
        Assert.True(app.Says("Open source, under the Apache 2.0 licence."));
        Assert.True(app.Says("engine fake-engine") || app.Says("Dighouse 0."));
        app.Press("How it looks");
        Assert.True(app.Shows("Earth, chosen"));
        app.Picture("looks-earth-1440");
        app.Press("Canopy");
        Assert.True(app.Shows("Canopy, chosen"));
        app.Picture("looks-canopy-1440");
        app.Press("Graphite");
        Assert.True(app.Shows("Graphite, chosen"));
        app.Press("Largest");
        app.Picture("looks-graphite-largest-1440");
        Assert.Contains("\"look\": \"Graphite\"", app.Settings);
        Assert.Contains("\"textSize\": \"largest\"", app.Settings);
        // The gear again goes back where Settings was opened from.
        app.Press("Settings");
        Assert.True(app.Shows("Find something"));
    }
}
