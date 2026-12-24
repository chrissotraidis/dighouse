using System.Text.Json.Nodes;

namespace Dighouse.Tests;

public class SafeHarnessTests
{
    [Fact]
    public void ADamagedClaudeChatIndexIsPreservedWhenStartingAnotherChat()
    {
        using var home = new Home();
        var folder = Directory.CreateDirectory(Path.Combine(Paths.Support, "Claude")).FullName;
        var index = Path.Combine(folder, "threads.json");
        File.WriteAllText(index, "{incomplete");
        var harness = new ClaudeHarness();
        Assert.Empty(harness.Threads);
        Assert.Equal("{incomplete", File.ReadAllText(index));
        var thread = harness.Create(home.Folder, "Another chat", "claude/haiku");
        Assert.Equal("{incomplete", File.ReadAllText(Assert.Single(Directory.GetFiles(folder, "threads.json.*.bak"))));
        Assert.Equal(thread.Title, new ClaudeHarness().Find(thread.Id)!.Title);
    }

    [Fact]
    public async Task TheLocalToolsRunWithoutAnyCodexProcess()
    {
        using var home = new Home();
        var engine = new Engine();
        try
        {
            await engine.StartTools(Repo.Tools, Environment.GetEnvironmentVariable("PATH") ?? "");
            Assert.True(engine.DirectToolsReady, engine.Problem);
            Assert.False(engine.Running);
            Assert.Contains("Charcoal hearth", await engine.CallTool("feature_guide", []));
            await Assert.ThrowsAsync<EngineError>(() => engine.CallTool("run_status", new() { ["project"] = home.Folder }));
        }
        finally { engine.Close(); }
    }

    [Fact]
    public async Task OfficialLoginAndStreamDriveAClaudeOnlyChat()
    {
        using var home = new Home();
        home.Set("DIGHOUSE_STREAM_FIXTURE", Repo.Shared("claude-stream.jsonl"));
        foreach (var key in new[] { "BROWSER", "CLAUDECODE", "CLAUDE_CODE_ENTRYPOINT", "ANTHROPIC_BASE_URL" }) home.Set(key, "inherited");
        var cli = home.File("fake_claude.py", """
            import json, os, pathlib, sys
            args = sys.argv[1:]
            assert not any(k in os.environ for k in ("BROWSER", "CLAUDECODE", "CLAUDE_CODE_ENTRYPOINT", "ANTHROPIC_BASE_URL"))
            flag = pathlib.Path(os.environ["DIGHOUSE_HOME"]) / "signed-in"
            if args == ["auth", "status", "--json"]:
                print(json.dumps({"loggedIn": flag.exists(), "subscriptionType": "max"}))
            elif args == ["auth", "login", "--claudeai"]:
                print("If the browser did not open: https://example.invalid/login", flush=True)
                assert input().strip() == "test-code"
                flag.touch()
            elif args == ["auth", "logout"]:
                flag.unlink()
            else:
                assert "--restricted" in args and args[args.index("--permission-mode") + 1] == "dontAsk" and "--strict-mcp-config" in args
                assert json.loads(args[args.index("--mcp-config") + 1])["mcpServers"]["dighouse"]["env"]["DIGHOUSE_KEYS"]
                assert args[args.index("--model") + 1] == "haiku"
                payload = json.loads(input())["message"]["content"]
                if payload[-1]["text"] == "Continue":
                    assert args[args.index("--resume") + 1] == "dighouse-test"
                else:
                    assert "--resume" not in args
                print(pathlib.Path(os.environ["DIGHOUSE_STREAM_FIXTURE"]).read_text().rstrip(), end="")
            """);
        var h = new ClaudeHarness { Binary = $"\"{Repo.Python}\" \"{cli}\"", ToolsBinary = Repo.Tools };
        h.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(h.SignInUrl) && h.SignInUrl is not null) h.SubmitCode("test-code"); };
        await h.SignIn().WaitAsync(TimeSpan.FromSeconds(15));
        Assert.True(h.Ready);
        var chat = new ChatModel { Engine = new Engine(), Claude = h, ModelID = () => "claude/haiku" };
        var steps = new List<string>();
        chat.OnToolFinished = (name, _) => steps.Add(name);
        h.Notify = chat.Handle;
        await chat.Open(null);
        await chat.Send("Use the guide");
        var first = Assert.Single(h.Threads);
        Assert.Equal(["feature_guide"], steps);
        Assert.Equal((23, 2000), chat.Usage[first.Id]);
        Assert.Equal(75, h.UsageLeft);
        Assert.Equal(["Use the guide", "I will check.", "The guide is ready."], first.Messages.Select(m => m.Text));
        await chat.Send("Continue");
        Assert.Equal("Continue", await chat.Undo());
        Assert.Null(first.Session);
        await chat.Compact();
        Assert.Contains(chat.Items, i => i.Text.StartsWith("Claude Code manages its own context"));
        await chat.Fork();
        Assert.Equal(2, h.Threads.Count);
        var copy = h.Find(chat.Active)!;
        Assert.NotEqual(first.Id, copy.Id);
        Assert.Equal(first.Messages.Count, copy.Messages.Count);
        Assert.Null(copy.Session);
        var project = Path.Combine(home.Folder, "project");
        await chat.Move(copy.Id, project);
        Assert.Equal(project, copy.Folder);
        Assert.Single(await chat.Search("guide", new HashSet<string> { project }));
        var reopened = new ClaudeHarness();
        Assert.Equal(project, reopened.Find(copy.Id)!.Folder);
        await h.SignOut();
        Assert.False(h.Ready);
    }

    [Fact]
    public async Task ADirectKeyBesideChatGptDoesNotEnableUnattendedCodex()
    {
        using var home = new Home();
        var app = new AppState(watch: false);
        Keys.Write("openai_api_key", "test-only");
        try
        {
            await app.Engine.Start(Repo.StandIn, Repo.Tools, Environment.GetEnvironmentVariable("PATH") ?? "", []);
            Assert.True(app.Engine.Ready);
            Assert.False(app.Engine.IsApiKey);
            app.StartTimedResearch(30);
            Assert.Empty(app.Store.Projects);
            Assert.Contains(app.Chat.Items, i => i.Text.Contains("Unattended timed searches need an OpenAI API key"));
            foreach (var id in new[] { "claude/haiku", "primary/gpt-6-luna" })
                await Assert.ThrowsAsync<EngineError>(() => app.Engine.Request("thread/start", new() { ["model"] = id }));
            await app.Engine.SignOut();
            Assert.Null(app.Engine.Account);
            Assert.Null((await app.Engine.Request("account/read")).Obj("account"));
        }
        finally { app.Engine.Close(); }
    }

    sealed class ReleaseFiles(bool corrupt) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var file = new byte[] { 1, 2, 3 };
            var digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(file));
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) {
                Content = request.RequestUri!.AbsolutePath.EndsWith("/SHA256SUMS")
                    ? new StringContent($"{digest}  {Updates.SetupName}\n") : new ByteArrayContent(corrupt ? [4] : file)
            });
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyTheInstallerThatMatchesTheReleaseManifestIsOffered(bool corrupt)
    {
        using var home = new Home("-fakeLatest", "9.9.9");
        var updates = new Updates();
        await updates.Check(true);
        Assert.NotNull(updates.CheckedNote);
        await updates.Download(new ReleaseFiles(corrupt));
        if (corrupt)
        {
            Assert.Null(updates.DownloadFolder);
            Assert.Contains("discarded", updates.CheckedNote);
        }
        else Assert.True(File.Exists(Path.Combine(updates.DownloadFolder!, Updates.SetupName)));
    }

    [Theory]
    [InlineData("http://localhost:11434/v1", true)]
    [InlineData("http://[::1]:1234/v1", true)]
    [InlineData("http://localhost:10100/v1", false)]
    [InlineData("https://remote.invalid/v1", false)]
    [InlineData("http://user@localhost:11434/v1", false)]
    public void LocalVisionRequiresALoopbackEndpoint(string url, bool allowed) =>
        Assert.Equal(allowed, Keys.LocalUrl(url) is not null);
}
