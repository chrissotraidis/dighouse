using System.Text.Json.Nodes;

namespace Dighouse.Tests;

public class ChatModelTests
{
    /// The saved chat both apps read, with its placeholders filled in as the expected file says.
    static (List<JsonObject> messages, JsonObject expected) SavedChat(string name)
    {
        var expected = Json.ParseObject(File.ReadAllText(Repo.Shared("engine", name + ".expected.json")))!;
        var raw = Json.ParseObject(File.ReadAllText(Repo.Shared("engine", name + ".json")))!["messages"]!.ToJsonString()
            .Replace("{thread}", expected.Str("thread")).Replace("{turn}", expected.Str("turn")).Replace("{text}", expected.Str("text")).Replace("{cwd}", "");
        return (Json.Parse(raw).Objs().ToList(), expected);
    }

    [Fact]
    public void ASavedChatShowsTheSameItemsAsOnTheMac()
    {
        using var home = new Home();
        var (messages, expected) = SavedChat("find-place");
        var chat = new ChatModel { Active = expected.Str("thread") };
        var grew = 0;
        chat.ItemGrew += _ => grew++;
        var wasRunning = false;
        foreach (var m in messages)
        {
            chat.Handle(m.Str("method")!, m.Obj("params") ?? []);
            wasRunning |= chat.Running;
        }
        var want = expected.Objs("items").ToList();
        Assert.Equal(want.Count, chat.Items.Count);
        foreach (var (item, w) in chat.Items.Zip(want))
        {
            Assert.Equal(w.Str("kind"), item.Kind.ToString().ToLowerInvariant());
            Assert.Equal(w.Str("text"), item.Text);
            Assert.Equal(w.Str("state"), item.State.ToString().ToLowerInvariant());
            Assert.Equal(expected.Str("turn"), item.Turn);
            if (w.Str("icon") is { } icon) Assert.Equal(icon, item.Icon);
            if (w.Str("tool") is { } tool) Assert.Equal(tool, item.Tool);
            if (w.At("details") is { } details) Assert.Equal(details.Strs(), item.Details);
        }
        Assert.True(wasRunning);
        Assert.Equal(expected.Bool("running"), chat.Running);
        Assert.Equal(expected.Int("usage_left"), chat.UsageLeft);
        Assert.Equal((expected.Int("tokens_used")!.Value, expected.Int("context_window")), chat.Usage[expected.Str("thread")!]);
        Assert.Equal(expected.Str("last_tool"), chat.LastTool[expected.Str("thread")!]);
        Assert.Empty(chat.Live);
        Assert.True(grew > 10);   // the answers arrived a few words at a time
    }

    [Fact]
    public async Task AMessageStartsAChatAndTheAnswerArrives()
    {
        using var home = new Home();
        var engine = new Engine();
        var chat = new ChatModel { Engine = engine, ModelID = () => "primary/gpt-6.1-terra", Instructions = () => "Be brief." };
        var ended = new TaskCompletionSource();
        engine.OnNotification = (method, message) =>
        {
            chat.Handle(method, message);
            if (method == "turn/completed") ended.TrySetResult();
        };
        engine.OnServerRequest = chat.HandleRequest;
        string? untitled = null;
        chat.OnUntitled = (_, text) => untitled = text;
        var finished = new List<string>();
        chat.OnToolFinished = (tool, _) => finished.Add(tool);
        await engine.Start(Repo.StandIn, Repo.Tools, Environment.GetEnvironmentVariable("PATH") ?? "", []);
        try
        {
            await chat.Open(null);
            Assert.Equal("New chat", chat.Title);
            await chat.Send("Where is Poverty Point?");
            await ended.Task.WaitAsync(TimeSpan.FromSeconds(30));
            for (var i = 0; i < 100 && chat.Running; i++) await Task.Delay(20);

            Assert.False(chat.Running);
            Assert.Equal(["User", "Agent", "Step", "Agent"], chat.Items.Select(i => i.Kind.ToString()));
            Assert.Equal("Where is Poverty Point?", chat.Items[0].Text);
            Assert.Equal("Looked up Poverty Point", chat.Items[2].Text);
            Assert.Contains("Louisiana", chat.Items[2].Result);
            Assert.Equal(["find_place"], finished);
            Assert.Equal("Where is Poverty Point?", untitled);
            // The chat is listed with the general chats, in Dighouse's own folder, and kept for the next launch.
            var thread = Assert.Single(chat.GeneralThreads);
            Assert.Equal(chat.Active, thread.Id);
            Assert.Equal("Where is Poverty Point?", chat.Title);
            Assert.Equal(thread.Id, Settings.Shared.Decode<Dictionary<string, List<ChatThread>>>("chatLists")![Paths.General].Single().Id);

            // Opening it again reads the same items back from the engine.
            chat.NewChat();
            Assert.Empty(chat.Items);
            await chat.Select(thread);
            Assert.Equal(["User", "Agent", "Step", "Agent"], chat.Items.Select(i => i.Kind.ToString()));
            Assert.Equal("Where is Poverty Point?", chat.Items[0].Text);

            await chat.Rename(thread, "  Poverty Point  ");
            Assert.Equal("Poverty Point", chat.Title);
            await chat.Archive(chat.GeneralThreads[0]);
            Assert.Empty(chat.GeneralThreads);
            Assert.Null(chat.Active);
            var archived = await chat.Archived(new HashSet<string> { Paths.General });
            Assert.Equal("Poverty Point", Assert.Single(archived).Thread.Title);
            Assert.True(await chat.Unarchive(archived[0]));
            Assert.Single(chat.GeneralThreads);
        }
        finally { engine.Stop(); }
    }

    [Fact]
    public void WindowsCommandsGetPlainNamesToo()
    {
        var command = ChatModel.Unwrapped("\"C:\\WINDOWS\\System32\\WindowsPowerShell\\v1.0\\powershell.exe\" -Command \"Get-Content -Raw RESEARCH.md\"");
        Assert.Equal("Get-Content -Raw RESEARCH.md", command);
        Assert.Equal("Read RESEARCH.md", ChatModel.DescribeCommand(command));
        Assert.Equal("Looked through the project folder", ChatModel.DescribeCommand("Get-ChildItem candidates"));
        Assert.Equal("Searched INDEX.md", ChatModel.DescribeCommand("Select-String -Pattern mound notes\\INDEX.md"));
        Assert.Equal("Ran a Python script", ChatModel.DescribeCommand("C:\\Users\\a\\python.exe script.py"));
        Assert.Equal("cat RESEARCH.md", ChatModel.Unwrapped("/bin/zsh -lc 'cat RESEARCH.md'"));
    }

    [Fact]
    public void ALongToolReplyIsCutShort()
    {
        var text = new string('a', 50_000) + "é";
        var kept = ChatModel.Shortened(text);
        Assert.StartsWith(new string('a', 40_000) + "\n\n… 50 KB in all", kept);
        Assert.EndsWith("the rest is not shown here.", kept);
        Assert.Equal("short", ChatModel.Shortened("short"));
    }
}
