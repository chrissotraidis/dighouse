using System.Text;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Dighouse;

public sealed record ChatThread(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    /// Whether the chat has a name of its own, rather than the start of its first message.
    [property: JsonPropertyName("named")] bool? Named = null)
{
    /// The title as a person sees it: a chat named from the start of a prompt can carry a box or a pair of coordinates,
    /// and a location never shows outside private/. ("Use find_gaps on the region (west -91.6, south 17.4, …" becomes
    /// "Use find_gaps on the region".)
    [JsonIgnore] public string Label => WithoutPlaces(Title);

    public static string WithoutPlaces(string text)
    {
        var s = text;
        string[] patterns =
        [
            @"\s*\([^()]*\b(west|south|east|north|lat|lon|latitude|longitude)\b[^()]*\)?",
            @"\b(west|south|east|north|lat|lon)\s*[=:]?\s*-?\d{1,3}(\.\d+)?",
            @"-?\d{1,3}\.\d{2,}\s*,\s*-?\d{1,3}\.\d{2,}",
            @"-?\d{1,3}\.\d{4,}",
        ];
        foreach (var p in patterns) s = Regex.Replace(s, p, "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s{2,}", " ").Trim(' ', ',', ';', ':', '(', '\t', '\n', '\r');
        return s.Length == 0 ? "Chat" : s;
    }
}

public sealed record Approval(JsonNode Id, string Message);

public static class Media
{
    /// Sample a few frames from a video so a model that reads images can see it. The app puts the system's own way in
    /// here; without one, a video is passed on as a file.
    public static Func<string, int, Task<List<string>>> Frames = (_, _) => Task.FromResult(new List<string>());
}

/// The conversations of the open scope (a project, or the general chat) and the live state of the one on screen.
public sealed class ChatModel : Observable
{
    List<ChatThread> threads = [], generalThreads = [];
    string? active;
    List<ChatItem> items = [];
    bool running, preparing, loading;
    Approval? approval;
    string draft = "";
    (string about, string text)? example;
    List<Attachment> attachments = [];
    int? usageLeft;

    public List<ChatThread> Threads { get => threads; private set { threads = value; Changed(); } }
    public List<ChatThread> GeneralThreads { get => generalThreads; private set { generalThreads = value; Changed(); } }
    public string? Active { get => active; set => Set(ref active, value); }
    public List<ChatItem> Items { get => items; private set { items = value; Changed(); } }
    public bool Running { get => running; private set => Set(ref running, value); }
    public bool Preparing { get => preparing; private set => Set(ref preparing, value); }
    public bool Loading { get => loading; private set => Set(ref loading, value); }
    public Approval? Approval { get => approval; private set => Set(ref approval, value); }
    public string Draft { get => draft; set => Set(ref draft, value); }
    /// A request put in the message box as an example for an app, and the app it is for. The box says so while the text
    /// is unchanged, and the text is cleared on leaving for another chat.
    public (string about, string text)? Example { get => example; set => Set(ref example, value); }
    public List<Attachment> Attachments { get => attachments; private set { attachments = value; Changed(); } }
    /// The chats with a run in progress, and the turn each is on.
    public Dictionary<string, string> Live { get; } = [];
    /// How much of each chat's context the model has used, from the engine's reports.
    public Dictionary<string, (int used, int? window)> Usage { get; } = [];
    /// Chats whose goal is still being worked on.
    public HashSet<string> Goals { get; } = [];
    /// What each chat's goal asks for, as set, for the bar at the top of a chat whose goal is running.
    public Dictionary<string, string> Objectives { get; } = [];
    /// The last Dighouse tool each chat's agent called, so a run can say which stage it is on.
    public Dictionary<string, string> LastTool { get; } = [];
    /// The furthest stage of a whole search each chat has reached, so going back to cut another slice does not step it back.
    public Dictionary<string, int> Furthest { get; } = [];
    /// The share of the account's usage left, as the engine last reported it.
    public int? UsageLeft { get => usageLeft; set => Set(ref usageLeft, value); }

    /// One item's words grew (the agent's answer arriving in pieces), so a screen can redraw that item alone.
    public event Action<ChatItem>? ItemGrew;

    /// The last few chats shown, so going back to one is instant.
    readonly Dictionary<string, List<ChatItem>> shown = [];
    readonly List<string> shownOrder = [];
    void Remember(string id, List<ChatItem> list)
    {
        shown[id] = list;
        shownOrder.Remove(id);
        shownOrder.Add(id);
        while (shownOrder.Count > 8) { shown.Remove(shownOrder[0]); shownOrder.RemoveAt(0); }
    }

    TimedResearch? timed;
    public TimedResearch Timed { get => timed ??= MakeTimed(); set => timed = value; }
    TimedResearch MakeTimed()
    {
        var timer = new TimedResearch
        {
            Request = async (method, parameters) =>
            {
                if (Engine is not { } engine) throw new EngineError("The engine is offline.");
                if (!engine.IsApiKey) throw new EngineError("Unattended timed searches need an OpenAI API key.");
                if (parameters.Str("threadId") is { } thread) await Resume(thread);
                return await engine.Request(method, parameters);
            },
            Turn = id => Live.GetValueOrDefault(id),
            Folder = id => FolderOf(id) ?? (Settings.Shared.String("timedThread") == id ? Settings.Shared.String("timedProject") : null),
        };
        timer.Announce = (id, message) => { if (Active == id) Note(message); };
        return timer;
    }

    public Engine? Engine;
    public ClaudeHarness? Claude;
    public Action<string>? SelectedThread;
    public Func<string> Instructions = () => "";
    public Func<ModelInfo?> Model = () => null;
    public Func<string> TimedInstructions = () => "";
    public Func<string?> ModelID = () => null;
    public Func<string?> Effort = () => null;
    /// Called for a chat that has no name yet, with the text it began with.
    public Action<string, string>? OnUntitled;
    public Action<string, JsonObject>? OnToolFinished;

    /// A tool call's arguments, with the folder init_project actually made in place of the one asked for:
    /// a taken name gets a number, and a bare name goes in the projects folder.
    public static JsonObject WithMadeFolder(JsonObject raw)
    {
        var args = (raw.Obj("arguments")?.DeepClone() as JsonObject) ?? [];
        if (raw.Str("tool") != "init_project") return args;
        var text = raw.Obj("result").Objs("content").Select(c => c.Str("text")).OfType<string>().FirstOrDefault();
        if (Json.ParseObject(text).Str("project") is { } made) args["project"] = made;
        return args;
    }

    /// Called when a run in a project ends, with the project's folder and whether the person stopped it.
    public Action<string, string, bool>? OnRunEnded;
    /// Called with the folder of a project the agent made, in whichever chat.
    public Action<string>? OnProjectMade;
    /// Called with the chat and the project folder when a run writes its summary.
    public Action<string, string>? OnAreaSummarized;
    /// Called when a chat's goal stops being worked on, with the chat and how it ended: complete, paused, blocked,
    /// usageLimited or budgetLimited.
    public Action<string, string>? OnGoalEnded;

    public string? Project { get; private set; }
    string? turn;
    /// Chats whose current turn the person stopped. An interrupted turn the person did not stop (the engine moving a
    /// goal on, or a message sent mid-turn) is not written into the record as their stop.
    readonly HashSet<string> stoppedByPerson = [];
    readonly HashSet<string> resumed = [];
    /// Chats started since launch. The engine can take a while to list a new chat, so these are kept until it does.
    readonly HashSet<string> startedHere = [];

    public string Scope => Project ?? Paths.General;
    public string Title => threads.Concat(generalThreads).FirstOrDefault(t => t.Id == Active)?.Label ?? "New chat";

    /// The chats saved for a project folder, open or not, for the sidebar and the project page.
    public List<ChatThread> Chats(string folder) => folder == Project ? threads : known.GetValueOrDefault(folder) ?? [];

    /// Ask the engine for a closed project's chats, when the person unfolds it in the sidebar.
    public async Task ListChats(string folder)
    {
        if (folder == Project || await List(folder) is not { } mine) return;
        known[folder] = KeepingNew(mine, known.GetValueOrDefault(folder) ?? [], folder);
        Remember();
        Changed(nameof(Threads));
    }

    /// The chats of each folder, kept between launches. The engine needs several seconds to list one folder's chats
    /// when there are thousands of Codex sessions on the PC, so the lists show from here and are refreshed behind.
    readonly Dictionary<string, List<ChatThread>> known = Settings.Shared.Decode<Dictionary<string, List<ChatThread>>>("chatLists") ?? [];

    /// Chats moved into a project. The engine lists a chat only once it has a message of its own, and a moved chat is a
    /// copy that has none yet, so it is kept here until the engine lists it.
    readonly Dictionary<string, List<ChatThread>> moved = Settings.Shared.Decode<Dictionary<string, List<ChatThread>>>("movedChats") ?? [];
    void SaveMoved() => Settings.Shared.Encode("movedChats", moved);

    /// Every chat Dighouse has listed, with its folder, for the Ctrl+K palette.
    public List<(string folder, ChatThread thread)> AllChats
    {
        get
        {
            var lists = new Dictionary<string, List<ChatThread>>(known) { [Paths.General] = generalThreads };
            if (Project is not null) lists[Project] = threads;
            return lists.OrderBy(l => l.Key, StringComparer.Ordinal).SelectMany(l => l.Value.Select(t => (l.Key, t))).ToList();
        }
    }

    public async Task Open(string? path)
    {
        Project = path;
        NewChat();
        GeneralThreads = known.GetValueOrDefault(Paths.General) ?? [];
        Threads = path is not null ? known.GetValueOrDefault(path) ?? [] : [];
        await RefreshThreads();
    }

    public async Task RefreshThreads()
    {
        if (Engine is not { Ready: true } && Claude is null) return;
        var scope = Project;
        var general = List(Paths.General);
        var own = List(scope);
        var (fresh, mine) = (await general, await own);
        // A chat that was just started may not be in the engine's list yet, so keep it.
        if (fresh is not null) GeneralThreads = KeepingNew(fresh, generalThreads);
        if (mine is not null && scope is not null)
        {
            // The person may have moved on while the engine was listing; the answer is still worth keeping.
            if (scope == Project) Threads = KeepingNew(mine, threads, scope); else known[scope] = KeepingNew(mine, known.GetValueOrDefault(scope) ?? [], scope);
            // Once the engine lists a moved chat itself, it no longer needs keeping.
            if (moved.GetValueOrDefault(scope) is { } kept && kept.Any(t => mine.Any(m => m.Id == t.Id)))
            {
                moved[scope] = kept.Where(t => !mine.Any(m => m.Id == t.Id)).ToList();
                SaveMoved();
            }
        }
        Remember();
    }

    void Remember()
    {
        known[Paths.General] = generalThreads;
        if (Project is not null) known[Project] = threads;
        Settings.Shared.Encode("chatLists", known);
    }

    List<ChatThread> KeepingNew(List<ChatThread> fresh, List<ChatThread> old, string? scope = null)
    {
        var keep = scope is not null ? moved.GetValueOrDefault(scope) ?? [] : [];
        var seen = fresh.Select(t => t.Id).ToHashSet();
        var missing = keep.Concat(old).Where(t => (t.Id == Active || startedHere.Contains(t.Id) || keep.Any(k => k.Id == t.Id)) && seen.Add(t.Id)).ToList();
        return [.. missing, .. fresh];
    }

    /// The chats stored for a folder, or null when there is no folder or the engine did not answer.
    async Task<List<ChatThread>?> List(string? cwd)
    {
        if (cwd is null) return null;
        var found = Claude?.Threads.Where(t => t.Folder == cwd && !t.Archived).Select(t => t.Row).ToList() ?? [];
        if (Engine is not { Ready: true } || await Engine.Try("thread/list", new JsonObject { ["cwd"] = cwd, ["limit"] = 40 }) is not { } listed)
            return [..found, .. (known.GetValueOrDefault(cwd) ?? []).Where(t => !t.Id.StartsWith("claude-"))];
        foreach (var t in listed.Objs("data"))
        {
            // A chat taken back to an earlier message can be listed twice; it is one chat.
            if (t.Str("id") is not { } id || found.Any(f => f.Id == id)) continue;
            var name = t.Str("name") ?? "";
            var title = name.Length == 0 ? t.Str("preview") ?? "" : name;
            found.Add(new ChatThread(id, title.Length == 0 ? "New chat" : Start(title, 80), name.Length > 0));
            if (name.Length == 0 && title.Length > 0) OnUntitled?.Invoke(id, title);
        }
        return found;
    }

    /// The first so many characters of a text.
    static string Start(string text, int count) => text.Length <= count ? text : text[..count];

    void Retitle(string id, string name, bool named)
    {
        ChatThread Renamed(ChatThread t) => t.Id == id ? t with { Title = name, Named = named ? true : t.Named } : t;
        Threads = threads.Select(Renamed).ToList();
        GeneralThreads = generalThreads.Select(Renamed).ToList();
        Remember();
    }

    /// Give a chat a name by its id, wherever it is listed.
    public async Task SetTitle(string id, string name)
    {
        if (Engine is not { } engine || name.Length == 0) return;
        if (Claude?.Find(id) is { } local) { local.Title = name; Claude.Save(); }
        else await engine.Try("thread/name/set", new JsonObject { ["threadId"] = id, ["name"] = name });
        Retitle(id, name, named: true);
    }

    /// An example that was never changed or sent does not follow the person into another chat.
    void DropExample()
    {
        if (Example is { } e && Draft == e.text) Draft = "";
        Example = null;
    }

    public void NewChat(bool keepAttachments = false)
    {
        DropExample();
        Active = null;
        Items = [];
        Running = false;
        Loading = false;
        if (!keepAttachments) Attachments = [];
    }

    public async Task Select(ChatThread thread)
    {
        if (Engine is not { } engine) return;
        if (Active is { } previous && items.Count > 0) Remember(previous, items);
        DropExample();
        Active = thread.Id;
        SelectedThread?.Invoke(thread.Id);
        if (Claude?.Find(thread.Id) is { } local)
        {
            Items = local.Items();
            Running = Live.TryGetValue(thread.Id, out turn);
            Loading = false;
            return;
        }
        // A chat opened before shows at once from memory while the engine reads it again.
        Items = shown.GetValueOrDefault(thread.Id) ?? [];
        Running = Live.ContainsKey(thread.Id);
        turn = Live.GetValueOrDefault(thread.Id);
        Loading = items.Count == 0;
        try
        {
            var turns = await ReadTurns(thread.Id, engine);
            if (Active != thread.Id) return;
            Items = ItemsOf(turns, raw => Item(raw, finished: true));
            // A goal starts its turns without a message from the person, so show it at the top.
            if ((await engine.Try("thread/goal/get", new JsonObject { ["threadId"] = thread.Id })).Obj("goal") is { } goal
                && goal.Str("objective") is { } objective && Active == thread.Id)
            {
                items.Insert(0, new ChatItem { Id = "goal-" + thread.Id, Kind = ChatItem.Kinds.Note, Text = GoalNote(objective) });
                Changed(nameof(Items));
                Objectives[thread.Id] = objective;
                if (goal.Str("status") == "active") Goals.Add(thread.Id);
                Changed(nameof(Goals));
            }
            Loading = false;
        }
        catch (EngineError error)
        {
            Items = [Problem(error.Message)];
            if (Active == thread.Id) Loading = false;
            return;
        }
        try
        {
            await Resume(thread.Id);
        }
        catch (EngineError error) when (error.Message.Contains("active writer"))
        {
            Note("This chat is open in another app, such as Codex, so it can be read here but not continued. Close it there, then open it again here.");
        }
        catch (EngineError error)
        {
            Add(Problem(error.Message));
        }
        if (Active == thread.Id) Loading = false;
    }

    /// Read the most recent chats into memory after launch, so the first open of a long one is as quick as going back
    /// to it. Only the engine's own record is read; no model is asked anything.
    public async Task PrefetchRecent()
    {
        if (Engine is not { } engine) return;
        for (var i = 0; i < 50 && generalThreads.Count == 0; i++) await Task.Delay(200);
        foreach (var thread in threads.Take(1).Concat(generalThreads.Take(2)).ToList())
        {
            if (thread.Id.StartsWith("claude-") || shown.ContainsKey(thread.Id) || thread.Id == Active) continue;
            try { Remember(thread.Id, ItemsOf(await ReadTurns(thread.Id, engine), raw => Item(raw, finished: true))); } catch (EngineError) { }
        }
    }

    /// Older chats come back whole from thread/read. Newer ones are stored page by page,
    /// and the engine refuses to return their turns that way, so read those a page at a time.
    static async Task<List<JsonObject>> ReadTurns(string id, Engine engine)
    {
        try
        {
            var read = await engine.Request("thread/read", new JsonObject { ["threadId"] = id, ["includeTurns"] = true });
            return read.Obj("thread").Objs("turns").ToList();
        }
        catch (EngineError error) when (error.Message.Contains("paginated"))
        {
            var turns = new List<JsonObject>();
            string? cursor = null;
            do
            {
                var query = new JsonObject { ["threadId"] = id, ["itemsView"] = "full", ["sortDirection"] = "asc", ["limit"] = 100 };
                if (cursor is not null) query["cursor"] = cursor;
                var page = await engine.Request("thread/turns/list", query);
                turns.AddRange(page.Objs("data"));
                cursor = page.Str("nextCursor");
            } while (cursor is not null);
            return turns;
        }
    }

    /// The engine has to load a stored chat before it can take another message.
    async Task Resume(string id)
    {
        if (Engine is not { } engine || resumed.Contains(id)) return;
        var settings = ThreadSettings(new JsonObject { ["threadId"] = id });
        if (Timed.Model(id) is { } pinned)
        {
            settings["model"] = pinned;
            // A session works in the project it started in. Resumed anywhere else (the app reopened on another project),
            // the sandbox would not let it write its own records, and it stopped saying so.
            settings["cwd"] = FolderOf(id) ?? Paths.General;
            settings["developerInstructions"] = TimedInstructions();
        }
        await engine.Request("thread/resume", settings);
        resumed.Add(id);
    }

    /// The folder a listed chat was started in.
    public string? FolderOf(string id) => AllChats.Where(c => c.thread.Id == id).Select(c => c.folder).FirstOrDefault();

    public async Task Rename(ChatThread thread, string name)
    {
        name = name.Trim();
        if (Engine is not { } engine || name.Length == 0) return;
        if (Claude?.Find(thread.Id) is { } local) { local.Title = name; Claude.Save(); }
        else await engine.Try("thread/name/set", new JsonObject { ["threadId"] = thread.Id, ["name"] = name });
        Retitle(thread.Id, name, named: false);
    }

    void Add(ChatItem item)
    {
        items.Add(item);
        Changed(nameof(Items));
    }

    /// A line from Dighouse itself in the chat, such as the command list. It is not sent to the model.
    public void Note(string text) => Add(new ChatItem { Id = Guid.NewGuid().ToString(), Kind = ChatItem.Kinds.Note, Text = text });

    /// The usage left in the tighter of the account's two windows.
    public static int? Left(JsonObject limits)
    {
        var used = new[] { "primary", "secondary" }.Select(k => limits.Obj(k).Int("usedPercent")).OfType<int>().ToList();
        return used.Count == 0 ? null : Math.Max(0, 100 - used.Max());
    }

    /// Every item of the turns read from the engine, each marked with its turn.
    public static List<ChatItem> ItemsOf(IEnumerable<JsonObject> turns, Func<JsonObject, ChatItem?> make)
    {
        var all = new List<ChatItem>();
        foreach (var t in turns)
        {
            var id = t.Str("id");
            foreach (var raw in t.Objs("items"))
            {
                if (make(raw) is not { } item) continue;
                item.Turn = id;
                all.Add(item);
            }
        }
        return all;
    }

    void Insert(ChatThread thread)
    {
        if (Project is null) GeneralThreads = [thread, .. generalThreads]; else Threads = [thread, .. threads];
    }

    /// Copy the open chat into a new one and open it, whole or up to and including one turn.
    public async Task Fork(string? through = null)
    {
        if (Engine is not { } engine || Active is not { } active) return;
        try
        {
            if (Claude?.Find(active) is { } source)
            {
                var duplicate = Claude.Create(source.Folder, Start("Copy of " + source.Title, 80), source.Model);
                var last = through is null ? source.Messages.Count - 1 : source.Messages.FindLastIndex(m => m.Turn == through);
                duplicate.Messages = source.Messages.Take(last + 1).ToList();
                Claude.Save();
                Insert(duplicate.Row);
                await Select(duplicate.Row);
                Remember();
                return;
            }
            var query = new JsonObject { ["threadId"] = active };
            if (through is not null) query["lastTurnId"] = through;
            var forked = await engine.Request("thread/fork", ThreadSettings(query));
            if (forked.Obj("thread").Str("id") is not { } id) throw new EngineError("No copy was made.");
            var title = "Copy of " + (threads.Concat(generalThreads).FirstOrDefault(t => t.Id == active)?.Title ?? "chat");
            var copy = new ChatThread(id, Start(title, 80), true);
            startedHere.Add(id);
            resumed.Add(id);
            Insert(copy);
            Remember();
            await engine.Try("thread/name/set", new JsonObject { ["threadId"] = id, ["name"] = copy.Title });
            await Select(copy);
            Note(through is null ? "This is a copy of the chat. What you do here leaves the original as it was."
                                 : "This is a copy of the chat up to that message. What you do here leaves the original as it was.");
        }
        catch (EngineError error)
        {
            Note(string.IsNullOrWhiteSpace(error.Message) ? "Could not copy the chat." : $"Could not copy the chat: {error.Message}");
        }
    }

    /// Carry a general chat into a project. The engine lists chats by the folder they started in, so the chat is
    /// copied whole into the project's folder, keeps its name, and the general one is archived. Returns the copy.
    public async Task<ChatThread> Move(string id, string path, string? projectName = null)
    {
        if (Claude?.Find(id) is { } local)
        {
            if (Live.ContainsKey(id)) throw new EngineError("The Claude chat could not be moved. Stop this chat before moving it.");
            local.Folder = path;
            local.Session = null;
            Claude.Save();
            GeneralThreads = generalThreads.Where(t => t.Id != id).ToList();
            known[path] = [local.Row, .. (known.GetValueOrDefault(path) ?? []).Where(t => t.Id != id)];
            if (Project == path) Threads = known[path];
            Remember();
            return local.Row;
        }
        if (Engine is not { } engine) throw new EngineError("The engine is not running.");
        var settings = ThreadSettings(new JsonObject { ["threadId"] = id });
        settings["cwd"] = path;
        var forked = await engine.Request("thread/fork", settings);
        if (forked.Obj("thread").Str("id") is not { } copy) throw new EngineError("The chat could not be moved.");
        var title = generalThreads.Concat(threads).FirstOrDefault(t => t.Id == id)?.Title ?? "Chat";
        // A chat still named after the workflow that began it ("What should I research? 4") is named for what it did.
        if (projectName is not null && ToolGuide.Workflows.Any(w => title == w.Title || title.StartsWith(w.Title + " "))) title = $"Choosing {projectName}";
        var carried = new ChatThread(copy, title, true);
        await engine.Try("thread/name/set", new JsonObject { ["threadId"] = copy, ["name"] = title });
        await engine.Try("thread/archive", new JsonObject { ["threadId"] = id });
        GeneralThreads = generalThreads.Where(t => t.Id != id).ToList();
        startedHere.Add(copy);
        moved[path] = [carried, .. moved.GetValueOrDefault(path) ?? []];
        SaveMoved();
        known[path] = [carried, .. (known.GetValueOrDefault(path) ?? []).Where(t => t.Id != copy)];
        if (Project == path) Threads = known[path];
        if (Active == id) NewChat();
        Remember();
        return carried;
    }

    /// The failure the chat ended on, if the last thing in it is one.
    public ChatItem? LastProblem =>
        !Running && items.LastOrDefault() is { Kind: ChatItem.Kinds.Step, State: ChatItem.States.Failed, Icon: "exclamationmark.triangle" } last ? last : null;

    /// Send the last message again after a failure. When there is no answer to take back, the failure is cleared and the message sent again.
    public async Task Retry()
    {
        if (items.LastOrDefault(i => i.Kind == ChatItem.Kinds.User) is not { } question) return;
        var text = question.Result ?? question.Text;
        if (await Undo() is null)
        {
            if (LastProblem is { } problem) items.RemoveAll(i => i.Id == problem.Id);
            items.RemoveAll(i => i.Id == question.Id);
            Changed(nameof(Items));
        }
        await Send(text);
    }

    public async Task Resend(string text)
    {
        if (await Undo() is null) return;
        await Send(text);
    }

    /// Take back the last message and its answer. Returns the message, so it can be edited and sent again.
    public async Task<string?> Undo()
    {
        if (Engine is not { } engine || Active is not { } active || Running) return null;
        if (Claude?.Find(active) is { } local)
        {
            int index = local.Messages.FindLastIndex(m => m.Role == "user");
            if (index < 0) return null;
            var original = local.Messages[index].Text;
            local.Messages.RemoveRange(index, local.Messages.Count - index);
            local.Session = null;
            Claude.Save();
            Items = local.Items();
            return original;
        }
        var lastMessage = items.LastOrDefault(i => i.Kind == ChatItem.Kinds.User);
        var last = lastMessage is null ? null : lastMessage.Result ?? lastMessage.Text;
        try
        {
            await Resume(active);
            // Roll back to just before the last message the person sent. Turns after it without a message of their own,
            // such as a summary made by /compact, go with it.
            var before = await ReadTurns(active, engine);
            var mine = before.FindLastIndex(t => t.Objs("items").Any(i => i.Str("type") == "userMessage"));
            var count = mine >= 0 ? before.Count - mine : 1;
            // Engines from late 2026 take the turn to go back to (thread/revert); older ones a count of turns.
            var turnId = before.Count == 0 ? null : before[mine >= 0 ? mine : before.Count - 1].Str("id");
            try
            {
                if (turnId is null) throw new EngineError("no turn to go back to");
                await engine.Request("thread/revert", new JsonObject { ["threadId"] = active, ["beforeTurnId"] = turnId });
            }
            catch (EngineError)
            {
                await engine.Request("thread/rollback", new JsonObject { ["threadId"] = active, ["numTurns"] = Math.Max(1, count) });
            }
            Items = ItemsOf(await ReadTurns(active, engine), raw => Item(raw, finished: true));
            return last;
        }
        catch (EngineError error)
        {
            Note($"Could not take the message back: {error.Message}");
            return null;
        }
    }

    /// Ask the engine to summarise the chat so far, so a long run has room to keep going.
    public async Task Compact()
    {
        if (Engine is not { } engine || Active is not { } active) return;
        try
        {
            if (Claude?.Find(active) is not null) { Note("Claude Code manages its own context window automatically as the chat grows."); return; }
            await Resume(active);
            await engine.Request("thread/compact/start", new JsonObject { ["threadId"] = active });
            Note("Shortening this chat. The model keeps a summary of what came before and carries on from there.");
        }
        catch (EngineError error)
        {
            Note($"Could not shorten the chat: {error.Message}");
        }
    }

    /// Give the chat a goal. The engine keeps taking turns until the goal is met or it needs the person.
    /// A workflow sets its name as the title, so the chat and its note show the name rather than the instructions.
    public async Task SetGoal(string objective, string? title = null, DateTimeOffset? deadline = null)
    {
        objective = objective.Trim();
        if (Engine is not { } engine || objective.Length == 0) return;
        if (deadline.HasValue && (!engine.IsApiKey || ModelInfo.ViaClaudeCode(ModelID() ?? ""))) return;
        if (Claude?.Find(Active) is not null || ModelInfo.ViaClaudeCode(ModelID() ?? ""))
        {
            await Send(objective, title);
            return;
        }
        title = title is null ? null : Fresh(title);
        var selectedModel = ModelID() ?? engine.DefaultModel;
        var goalThread = Active;
        try
        {
            if (Active is null)
            {
                var settings = ThreadSettings([]);
                if (deadline is not null) settings["developerInstructions"] = TimedInstructions();
                var started = await engine.Request("thread/start", settings);
                if (started.Obj("thread").Str("id") is not { } id) throw new EngineError("No chat was created.");
                Active = id;
                goalThread = id;
                selectedModel = settings.Str("model") ?? started.Str("model") ?? selectedModel;
                resumed.Add(id);
                startedHere.Add(id);
                Insert(new ChatThread(id, Start(title ?? objective, 80), title is not null));
                Remember();
                if (title is not null) await engine.Try("thread/name/set", new JsonObject { ["threadId"] = id, ["name"] = title });
                else OnUntitled?.Invoke(id, objective);
            }
            else
            {
                await Resume(Active);
            }
            if (goalThread is not { } chat) return;
            if (deadline is not null && selectedModel is null) throw new EngineError("Choose a model to start timed research.");
            Note(GoalNote(objective));
            Running = true;
            Objectives[chat] = objective;
            Goals.Add(chat);
            Changed(nameof(Goals));
            if (deadline is { } ends && selectedModel is not null) Timed.Start(chat, selectedModel, ends);
            await engine.Request("thread/goal/set", new JsonObject { ["threadId"] = chat, ["objective"] = objective, ["status"] = "active" });
        }
        catch (EngineError error)
        {
            Running = false;
            if (goalThread is not null && deadline is not null) { Timed.Remove(goalThread); Goals.Remove(goalThread); Changed(nameof(Goals)); }
            Note($"Could not set the goal: {error.Message}");
        }
    }

    public static string GoalNote(string objective)
    {
        var name = ToolGuide.WorkflowSentAs(objective)?.Title ?? objective;
        return $"**Goal:** {name}\n\nThe agent keeps working, turn after turn, until this is done or it needs you. Stop ends it.";
    }

    /// A workflow names its chat, so a second chat from the same workflow gets a number and the two can be told apart.
    string Fresh(string title)
    {
        var taken = (Project is null ? generalThreads : threads).Select(t => t.Title).ToHashSet();
        if (!taken.Contains(title)) return title;
        var n = 2;
        while (taken.Contains($"{title} {n}")) n++;
        return $"{title} {n}";
    }

    /// A chat found by search or in the archive, with the folder it belongs to.
    public sealed record Found(ChatThread Thread, string Folder, string Snippet)
    {
        public string Id => Thread.Id;
    }

    /// Every Dighouse chat with the file the engine keeps it in, listed once and kept for the next search.
    List<(Found found, string path)> library = [];

    /// Dighouse's chats whose messages contain every word typed. The engine's own search reads every Codex chat on the PC
    /// and took over a minute, so this lists Dighouse's folders and reads only their chat files.
    public async Task<List<Found>> Search(string term, IReadOnlySet<string> folders)
    {
        var words = term.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (Engine is not { } engine || words.Count == 0) return [];
        if (library.Count == 0)
        {
            var lists = await Task.WhenAll(folders.Select(async folder =>
            {
                var part = new List<(Found, string)>();
                if (await engine.Try("thread/list", new JsonObject { ["cwd"] = folder, ["limit"] = 100 }) is not { } listed) return part;
                foreach (var t in listed.Objs("data"))
                {
                    if (t.Str("path") is { } path && MakeFound(t, "", folders) is { } f) part.Add((f, path));
                }
                return part;
            }));
            library = lists.SelectMany(l => l).ToList();
        }
        var matches = Claude?.Threads.Where(t => !t.Archived && folders.Contains(t.Folder))
            .Select(t => (t, hit: t.Messages.FirstOrDefault(m => words.All(w => m.Text.Contains(w, StringComparison.OrdinalIgnoreCase)))))
            .Where(p => p.hit is not null || words.All(w => p.t.Title.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .Select(p => new Found(p.t.Row, p.t.Folder, Start(p.hit?.Text ?? p.t.Title, 160))).ToList() ?? [];
        var shelf = library;
        matches.AddRange(await Task.Run(() => shelf.Select(entry => Match(words, entry.path) is { } snippet ? entry.found with { Snippet = snippet } : null).OfType<Found>().ToList()));
        return matches;
    }

    /// The first message in a chat file that holds every word, cut down to a line around the first word, or null.
    public static string? Match(IReadOnlyList<string> words, string path)
    {
        string text;
        try { text = File.ReadAllText(path, Encoding.UTF8); } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        var messages = new List<string>();
        // Chats are written in two formats: newer ones log user_message and agent_message events, older ones item_completed events.
        foreach (var line in text.Split('\n'))
        {
            if (!(line.Contains("\"user_message\"") || line.Contains("\"agent_message\"") || line.Contains("\"UserMessage\"") || line.Contains("\"AgentMessage\""))) continue;
            if (Json.ParseObject(line).Obj("payload") is not { } payload) continue;
            if (payload.Str("message") is { } message && payload.Str("type") is "user_message" or "agent_message")
            {
                messages.Add(Mentions.Visible(message));
            }
            else if (payload.Obj("item") is { } item && item.Str("type") is "UserMessage" or "AgentMessage")
            {
                var parts = item.Objs("content").Select(c => c.Str("text")).OfType<string>().ToList();
                if (parts.Count > 0) messages.Add(Mentions.Visible(string.Join("\n", parts)));
            }
        }
        var all = string.Join("\n", messages).ToLowerInvariant();
        if (!words.All(all.Contains)) return null;
        var hit = messages.FirstOrDefault(m => words.Any(m.ToLowerInvariant().Contains)) ?? "";
        var at = hit.ToLowerInvariant().IndexOf(words[0], StringComparison.Ordinal);
        if (at < 0) return Start(hit, 160);
        var (from, to) = (Math.Max(0, at - 60), Math.Min(hit.Length, at + words[0].Length + 100));
        return (from > 0 ? "…" : "") + hit[from..to].Replace("\n", " ") + (to < hit.Length ? "…" : "");
    }

    /// Dighouse's archived chats, newest first.
    public async Task<List<Found>> Archived(IReadOnlySet<string> folders)
    {
        var all = Claude?.Threads.Where(t => t.Archived && folders.Contains(t.Folder)).Select(t => new Found(t.Row, t.Folder, "")).ToList() ?? [];
        if (Engine is not { } engine) return all;
        foreach (var folder in folders)
        {
            if (await engine.Try("thread/list", new JsonObject { ["cwd"] = folder, ["archived"] = true, ["limit"] = 40 }) is not { } listed) continue;
            all.AddRange(listed.Objs("data").Select(t => MakeFound(t, "", folders)).OfType<Found>());
        }
        return all;
    }

    static Found? MakeFound(JsonObject t, string snippet, IReadOnlySet<string> folders)
    {
        if (t.Str("id") is not { } id || t.Str("cwd") is not { } cwd || !folders.Contains(cwd)) return null;
        var name = t.Str("name") ?? "";
        var title = name.Length == 0 ? Mentions.Visible(t.Str("preview") ?? "Chat") : name;
        var words = ToolGuide.WorkflowSentAs(title)?.Title ?? title;
        return new Found(new ChatThread(id, Start(words, 80), name.Length > 0), cwd, snippet.Trim());
    }

    /// Bring an archived chat back to the sidebar.
    public async Task<bool> Unarchive(Found found)
    {
        if (Claude?.Find(found.Thread.Id) is { } local) { local.Archived = false; Claude.Save(); }
        else if (Engine is not { } engine || await engine.Try("thread/unarchive", new JsonObject { ["threadId"] = found.Thread.Id }) is null) return false;
        if (found.Folder == Scope) Insert(found.Thread);
        else known[found.Folder] = [found.Thread, .. known.GetValueOrDefault(found.Folder) ?? []];
        Remember();
        return true;
    }

    public async Task Archive(ChatThread thread)
    {
        if (Engine is not { } engine) return;
        if (Claude?.Find(thread.Id) is { } local) { local.Archived = true; Claude.Save(); }
        else await engine.Try("thread/archive", new JsonObject { ["threadId"] = thread.Id });
        Threads = threads.Where(t => t.Id != thread.Id).ToList();
        GeneralThreads = generalThreads.Where(t => t.Id != thread.Id).ToList();
        Remember();
        if (Active == thread.Id) NewChat();
    }

    public void Attach(string path)
    {
        if (!File.Exists(path) || attachments.Any(a => a.Path == path)) return;
        Attachments = [.. attachments, new Attachment(path)];
    }

    public void Detach(Attachment attachment) => Attachments = attachments.Where(a => a != attachment).ToList();

    /// Send a message. A title names the chat when this message starts one.
    public async Task Send(string text, string? title = null)
    {
        text = text.Trim();
        if (Engine is not { } engine || (text.Length == 0 && attachments.Count == 0)) return;
        if (Active is { } busy && busy.StartsWith("claude-") && Live.ContainsKey(busy))
        {
            Draft = text;
            Note("Press Stop or wait for Claude to finish before sending another message.");
            return;
        }
        title = Active is null && title is not null ? Fresh(title) : title;
        var sending = attachments;
        Attachments = [];
        var said = new ChatItem { Id = Guid.NewGuid().ToString(), Kind = ChatItem.Kinds.User, Text = Mentions.Visible(text) };
        if (ToolGuide.WorkflowSentAs(text) is { } flow) { said.Text = flow.Title; said.Result = text; }
        said.Images = sending.Where(a => a.Kind == Attachment.Kinds.Image).Select(a => a.Path).ToList();
        said.Files = sending.Where(a => a.Kind != Attachment.Kinds.Image).Select(a => a.Name).ToList();
        Add(said);

        var input = new JsonArray();
        var notes = new List<string>();
        Preparing = true;
        foreach (var file in sending)
        {
            switch (file.Kind)
            {
                case Attachment.Kinds.Image:
                    input.Add(new JsonObject { ["type"] = "localImage", ["path"] = file.Path });
                    break;
                case Attachment.Kinds.Audio:
                    if (Model()?.HearsAudio == true) input.Add(new JsonObject { ["type"] = "localAudio", ["path"] = file.Path });
                    else notes.Add($"Attached audio file, which this model cannot hear directly: {file.Path}");
                    break;
                case Attachment.Kinds.Video:
                    var frames = await Media.Frames(file.Path, 6);
                    foreach (var frame in frames) input.Add(new JsonObject { ["type"] = "localImage", ["path"] = frame });
                    notes.Add(frames.Count == 0 ? $"Attached video file: {file.Path}"
                        : $"The {frames.Count} images above are frames sampled evenly through the video {file.Name} ({file.Path}).");
                    break;
                default:
                    notes.Add($"Attached file: {file.Path}");
                    break;
            }
        }
        Preparing = false;
        var full = string.Join("\n\n", new[] { text }.Concat(notes).Where(s => s.Length > 0));
        if (full.Length > 0) input.Add(new JsonObject { ["type"] = "text", ["text"] = full });

        try
        {
            var selected = ModelID() ?? "";
            if (Claude?.Find(Active) is not null || ModelInfo.ViaClaudeCode(selected))
            {
                if (Claude is not { Ready: true }) throw new EngineError("Claude Code is not signed in. Press Sign in with Claude in Settings, Account and models.");
                var local = Claude.Find(Active);
                if (local is null)
                {
                    local = Claude.Create(Scope, Start(title ?? text, 80), selected);
                    if (Active is not null) Items = [said];
                    Active = local.Id;
                    Insert(local.Row);
                    Remember();
                }
                if (ModelInfo.ViaClaudeCode(selected)) local.Model = selected;
                await Claude.Send(local, input, Instructions(), Effort());
                return;
            }
            if (Active is not null) await Resume(Active);
            if (Running && turn is not null && Active is not null)
            {
                await engine.Request("turn/steer", new JsonObject { ["threadId"] = Active, ["expectedTurnId"] = turn, ["input"] = input });
                return;
            }
            if (Active is null)
            {
                var started = await engine.Request("thread/start", ThreadSettings([]));
                if (started.Obj("thread").Str("id") is not { } id) throw new EngineError("No chat was created.");
                Active = id;
                resumed.Add(id);
                startedHere.Add(id);
                Insert(new ChatThread(id, title ?? Start(text.Length == 0 ? sending.FirstOrDefault()?.Name ?? "Chat" : text, 80), title is not null));
                Remember();
                if (title is not null) await engine.Try("thread/name/set", new JsonObject { ["threadId"] = id, ["name"] = title });
                else if (text.Length > 0) OnUntitled?.Invoke(id, Mentions.Visible(text));
            }
            Running = true;
            var query = new JsonObject { ["threadId"] = Active ?? "", ["input"] = input };
            if (((Active is not null ? Timed.Model(Active) : null) ?? ModelID()) is { } model) query["model"] = model;
            if (Effort() is { } effort) query["effort"] = effort;
            await engine.Request("turn/start", query);
        }
        catch (EngineError error)
        {
            Running = false;
            Add(Problem(error.Message));
        }
    }

    public async Task Stop()
    {
        if (Engine is not { } engine || Active is not { } active || turn is null) return;
        stoppedByPerson.Add(active);
        if (Claude?.Find(active) is not null) { Claude.Stop(active); return; }
        Timed.Remove(active);
        // A chat with a goal would start its next turn on its own, so pause the goal first.
        if (Goals.Contains(active)) await engine.Try("thread/goal/set", new JsonObject { ["threadId"] = active, ["status"] = "paused" });
        await engine.Try("turn/interrupt", new JsonObject { ["threadId"] = active, ["turnId"] = turn });
    }

    /// Stop the goal in the chat on screen: pause it so no next turn starts, and end the turn running now, if any.
    public async Task StopGoal()
    {
        if (Engine is not { } engine || Active is not { } active) return;
        stoppedByPerson.Add(active);
        if (Claude?.Find(active) is not null) { Claude.Stop(active); return; }
        Timed.Remove(active);
        await engine.Try("thread/goal/set", new JsonObject { ["threadId"] = active, ["status"] = "paused" });
        Goals.Remove(active);
        Changed(nameof(Goals));
        if (Live.GetValueOrDefault(active) is { Length: > 0 } current) await engine.Try("turn/interrupt", new JsonObject { ["threadId"] = active, ["turnId"] = current });
    }

    /// Stop the run in one chat, whichever chat is on screen.
    public async Task StopChat(string thread)
    {
        if (Engine is not { } engine) return;
        stoppedByPerson.Add(thread);
        if (Claude?.Find(thread) is not null) { Claude.Stop(thread); return; }
        var hadTimer = Timed.Model(thread) is not null;
        var currentTurn = Live.GetValueOrDefault(thread);
        Timed.Remove(thread);
        if (hadTimer || Goals.Contains(thread)) await engine.Try("thread/goal/set", new JsonObject { ["threadId"] = thread, ["status"] = "paused" });
        if (!string.IsNullOrEmpty(currentTurn)) await engine.Try("turn/interrupt", new JsonObject { ["threadId"] = thread, ["turnId"] = currentTurn });
    }

    public async Task StopAll()
    {
        foreach (var thread in Live.Keys.Concat(Goals).Concat(Timed.ThreadIDs).ToHashSet()) await StopChat(thread);
    }

    public void Answer(bool allow)
    {
        if (Approval is not { } asked) return;
        Engine?.Respond(asked.Id, new JsonObject { ["action"] = allow ? "accept" : "decline", ["content"] = new JsonObject() });
        Approval = null;
    }

    /// How every chat is started: no questions asked of the person, and the model's own commands kept to the chat's
    /// folder. The same on both systems (ChatModel.swift), and no looser.
    JsonObject ThreadSettings(JsonObject extra)
    {
        var settings = new JsonObject
        {
            ["cwd"] = Scope,
            ["approvalPolicy"] = "never",
            ["serviceName"] = "Dighouse",
            ["developerInstructions"] = Instructions(),
        };
        if (Engine is not null) Engine.ApplySandbox(settings, readOnly: false);
        else settings["sandbox"] = "workspace-write";
        if (ModelID() is { } model) settings["model"] = model;
        foreach (var (key, value) in extra) settings[key] = value?.DeepClone();
        return settings;
    }

    static ChatItem Problem(string text) => new()
    {
        Id = Guid.NewGuid().ToString(), Kind = ChatItem.Kinds.Step, Text = EngineError.Plain(text), Icon = "exclamationmark.triangle", State = ChatItem.States.Failed,
    };

    // MARK: what the engine tells us

    public void Handle(string method, JsonObject message)
    {
        if (method == "account/rateLimits/updated" && message.Obj("rateLimits") is { } limits)
        {
            UsageLeft = Left(limits);
            if (UsageLeft is { } left && left < TimedResearch.UsageFloor) Timed.CloseForUsage(left);
        }
        if (message.Str("threadId") is not { } thread) return;
        var item = message.Obj("item");
        // Runs carry on while another chat is on screen, so keep track of every chat's turn.
        if (method == "turn/started") { Live[thread] = message.Obj("turn").Str("id") ?? ""; Changed(nameof(Live)); }
        if (method == "turn/completed")
        {
            Live.Remove(thread);
            Changed(nameof(Live));
            // The chat on screen belongs to the open project; a run elsewhere is found by the list its chat is in.
            var folder = thread == Active ? Project : known.Where(k => k.Value.Any(t => t.Id == thread)).Select(k => k.Key).FirstOrDefault();
            if (folder is not null && folder != Paths.General)
                OnRunEnded?.Invoke(thread, folder, message.Obj("turn").Str("status") == "interrupted" && stoppedByPerson.Contains(thread));
            stoppedByPerson.Remove(thread);
        }
        var ours = item is not null && item.Str("type") == "mcpToolCall" && item.Str("server") == "dighouse";
        if (method == "item/started" && ours && item!.Str("tool") is { } tool)
        {
            LastTool[thread] = tool;
            var reached = Array.FindIndex(ToolGuide.Stages, s => s.Tools.Contains(tool));
            if (reached >= 0) Furthest[thread] = Math.Max(Furthest.GetValueOrDefault(thread), reached);
            Changed(nameof(LastTool));
        }
        if (method == "thread/tokenUsage/updated" && message.Obj("tokenUsage") is { } use)
        {
            Usage[thread] = (use.Obj("last").Int("totalTokens") ?? use.Obj("total").Int("totalTokens") ?? 0, use.Int("modelContextWindow"));
            Changed(nameof(Usage));
        }
        if (method == "thread/goal/updated")
        {
            var goal = message.Obj("goal");
            var status = goal.Str("status") ?? "";
            if (goal.Str("objective") is { } objective) Objectives[thread] = objective;
            Timed.GoalChanged(thread, status);
            if (status == "active") Goals.Add(thread);
            else
            {
                Goals.Remove(thread);
                OnGoalEnded?.Invoke(thread, status);
            }
            Changed(nameof(Goals));
        }
        if (method == "thread/goal/cleared") { Timed.Remove(thread); Goals.Remove(thread); Changed(nameof(Goals)); }
        // A project made in any chat joins the list, including one a timed session makes while another page is showing.
        if (method == "item/completed" && ours && item!.Str("tool") == "init_project" && WithMadeFolder(item!).Str("project") is { } made) OnProjectMade?.Invoke(made);
        // An area's summary written in any chat: a timed session in the background gets its second opinions area by area.
        if (method == "item/completed" && ours && item!.Str("tool") == "write_summary" && item.Obj("arguments").Str("project") is { } summarized)
            OnAreaSummarized?.Invoke(thread, summarized);
        if (method == "turn/completed" && message.Obj("turn").Obj("error") is { } failure) Timed.Failed(thread, failure);
        if (thread != Active) return;
        switch (method)
        {
            case "turn/started":
                Running = true;
                turn = message.Obj("turn").Str("id");
                break;
            case "turn/plan/updated":
                var card = new ChatItem { Id = "plan-" + (message.Str("turnId") ?? ""), Kind = ChatItem.Kinds.Plan, Text = message.Str("explanation") ?? "" };
                card.Plan = message.Objs("plan").Select(p => new PlanStep(p.Str("step") ?? "", p.Str("status") ?? "")).ToList();
                Put(card);
                break;
            case "item/started":
                if (item is null || item.Str("type") == "userMessage" || Item(item, finished: false) is not { } fresh) return;
                fresh.Turn = message.Str("turnId");
                Add(fresh);
                break;
            case "item/agentMessage/delta":
                if (message.Str("itemId") is not { } growing || items.FirstOrDefault(i => i.Id == growing) is not { } target) return;
                target.Text += message.Str("delta") ?? "";
                ItemGrew?.Invoke(target);
                break;
            case "item/completed":
                if (item is null || item.Str("type") == "userMessage") return;
                if (Item(item, finished: true) is not { } done)
                {
                    if (items.RemoveAll(i => i.Id == item.Str("id")) > 0) Changed(nameof(Items));
                    return;
                }
                done.Turn = message.Str("turnId");
                Put(done);
                if (ours && done.State != ChatItem.States.Failed) OnToolFinished?.Invoke(item.Str("tool") ?? "", WithMadeFolder(item));
                break;
            case "turn/completed":
                Running = false;
                turn = null;
                // A step still open when the turn ends will not finish: say so if the person stopped it, otherwise just close it.
                var stopped = message.Obj("turn").Str("status") == "interrupted";
                foreach (var open in items.Where(i => i.State == ChatItem.States.Running))
                {
                    open.State = stopped ? ChatItem.States.Failed : ChatItem.States.Done;
                    if (stopped) open.Text += " (stopped)";
                }
                if (message.Obj("turn").Obj("error").Str("message") is { } why) items.Add(Problem(why));
                Changed(nameof(Items));
                _ = RefreshThreads();
                break;
        }
    }

    /// Put an item in the place of the one with its id, or at the end.
    void Put(ChatItem item)
    {
        var at = items.FindIndex(i => i.Id == item.Id);
        if (at >= 0) items[at] = item; else items.Add(item);
        Changed(nameof(Items));
    }

    public void HandleRequest(JsonNode id, string method, JsonObject message)
    {
        if (method != "mcpServer/elicitation/request")
        {
            Engine?.Refuse(id, "Dighouse does not grant this kind of request yet.");
            return;
        }
        if (message.Str("serverName") == "dighouse")
            Engine?.Respond(id, new JsonObject { ["action"] = "accept", ["content"] = new JsonObject() });   // the app's own tools
        else
            Approval = new Approval(id.DeepClone(), message.Str("message") ?? "A tool is asking for permission.");
    }

    /// Where the picture a tool made was saved, so the chat can show the file.
    List<string> Pictures(string tool, JsonObject args)
    {
        if (Project is not { } root) return [];
        string tile = args.Str("tile") ?? "", style = args.Str("style") ?? "composite";
        return tool switch
        {
            "view_tile" => [$"{root}/data/tiles/{tile}-{style}.png"],
            "view_terrain" => [$"{root}/data/tiles/{args.Str("terrain") ?? ""}-overview-{style}.png"],
            "cut_section" => args.Str("candidate") is { Length: > 0 } candidate ? [$"{root}/candidates/img/{candidate}-section.png"] : [$"{root}/data/tiles/{tile}-section.png"],
            _ => [],
        };
    }

    /// A tool's reply as kept in the chat: a source read in full can be hundreds of thousands of characters, which the
    /// chat never shows and which slows every update of the list, so only the start is kept. The agent has the rest.
    public static string Shortened(string text)
    {
        const int limit = 40_000;
        var bytes = Encoding.UTF8.GetByteCount(text);
        if (bytes <= limit) return text;
        // Cut on a whole character, never between the two halves of one.
        var end = Math.Min(limit, text.Length);
        if (char.IsHighSurrogate(text[end - 1])) end--;
        return text[..end] + $"\n\n… {bytes / 1000} KB in all; the rest is not shown here.";
    }

    /// A plain name for a shell command the agent ran, from its first program and the files it names.
    public static string DescribeCommand(string command)
    {
        var words = command.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "Ran a command";
        var program = Leaf(words[0]);
        // A file is a path, or a name with a short lettered extension (RESEARCH.md); "1.46," and "C-003." are not.
        var files = words.Skip(1).Select(w => w.Trim(';', '|', '&', ')', ',', '"', '\''))
            .Where(w => !w.StartsWith('-') && !w.Contains('\'') && (w.Contains('/') || w.Contains('\\') || Regex.IsMatch(w, @"^[\w.-]+\.[A-Za-z][A-Za-z0-9]{0,4}$")))
            .Select(Leaf);
        var named = string.Join(", ", files.Take(2));
        return program switch
        {
            "cat" or "sed" or "head" or "tail" or "less" or "nl" or "Get-Content" or "type" => named.Length == 0 ? "Read a file" : $"Read {named}",
            "ls" or "find" or "tree" or "Get-ChildItem" or "dir" => "Looked through the project folder",
            "rg" or "grep" or "Select-String" or "findstr" => named.Length == 0 ? "Searched the files" : $"Searched {named}",
            "wc" => named.Length == 0 ? "Counted lines" : $"Counted lines in {named}",
            "python" or "python3" or "uv" => "Ran a Python script",
            "curl" or "wget" => "Fetched a web address",
            _ => "Ran a command",
        };
    }

    /// The last part of a path, with / or \ between its parts, and without a program's ".exe".
    static string Leaf(string path)
    {
        var name = path.TrimEnd('/', '\\').Split('/', '\\').Last();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    /// The command a shell was asked to run, without the shell in front: zsh -lc on the Mac, PowerShell -Command on Windows.
    public static string Unwrapped(string command)
    {
        foreach (var flag in new[] { " -lc ", " -Command " })
        {
            var at = command.IndexOf(flag, StringComparison.Ordinal);
            if (at >= 0) return command[(at + flag.Length)..].Trim('\'', '"');
        }
        return command;
    }

    /// One thing the engine reports, as the chat shows it. Null for what the chat leaves out.
    public ChatItem? Item(JsonObject raw, bool finished)
    {
        if (raw.Str("id") is not { } id || raw.Str("type") is not { } type) return null;
        var status = raw.Str("status") ?? "";
        var failed = status == "failed" || raw.At("error") is JsonObject || (raw.Int("exitCode") ?? 0) != 0;
        var state = failed ? ChatItem.States.Failed : finished ? ChatItem.States.Done : ChatItem.States.Running;
        ChatItem Step(string icon, string text, string? tool = null) => new() { Id = id, Kind = ChatItem.Kinds.Step, Text = text, Icon = icon, State = state, Tool = tool };
        switch (type)
        {
            case "userMessage":
            {
                var content = raw.Objs("content").ToList();
                var said = new ChatItem { Id = id, Kind = ChatItem.Kinds.User, Text = Mentions.Visible(string.Join("\n", content.Select(c => c.Str("text")).OfType<string>())) };
                if (ToolGuide.WorkflowSentAs(said.Text) is { } flow) { said.Result = said.Text; said.Text = flow.Title; }
                said.Images = content.Select(c => c.Str("path")).OfType<string>().ToList();
                return said;
            }
            case "agentMessage":
                return new ChatItem { Id = id, Kind = ChatItem.Kinds.Agent, Text = raw.Str("text") ?? "" };
            case "reasoning":
            {
                var summary = string.Join("\n\n", raw.Strs("summary")).Trim();
                if (!finished || summary.Length == 0) return null;
                var s = Step("brain", "Thought it through", "thinking");
                s.Result = summary;
                return s;
            }
            case "mcpToolCall":
            {
                var tool = raw.Str("tool") ?? "";
                var args = raw.Obj("arguments") ?? [];
                var ours = raw.Str("server") == "dighouse";
                var (icon, text) = ours ? ToolGuide.Describe(tool, args) : ("puzzlepiece.extension", $"{raw.Str("server") ?? "tool"}: {tool}");
                var s = Step(icon, text, tool);
                s.Details = args.Where(a => a.Key != "project").OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => $"{a.Key}: {a.Value.Shown()}").ToList();
                s.Result = Shortened(string.Join("\n", raw.Obj("result").Objs("content").Select(c => c.Str("text")).OfType<string>()));
                if (raw.Obj("error").Str("message") is { } failure) s.Result = failure;
                if (ours && finished && !failed)
                {
                    s.Images = Pictures(tool, args);
                    s.ShowsImage = tool == "cut_section";
                    if (tool == "quick_look" && Json.ParseObject(s.Result).Str("picture") is { } picture)
                    {
                        s.Images = [picture];
                        s.ShowsImage = true;
                    }
                    if (tool == "init_project") s.ProjectPath = WithMadeFolder(raw).Str("project");
                }
                return s;
            }
            case "commandExecution":
            {
                var command = Unwrapped(raw.Str("command") ?? "a command");
                var s = Step("terminal", DescribeCommand(command), "shell");
                s.Details = [command];
                s.Result = raw.Str("aggregatedOutput") is { } said ? Shortened(said) : null;
                return s;
            }
            case "fileChange":
            {
                var changes = raw.Objs("changes").ToList();
                var s = Step("doc.text", $"Edited {Math.Max(changes.Count, 1)} file{(changes.Count > 1 ? "s" : "")}", "edit");
                s.Details = changes.Select(c => c.Str("path")).OfType<string>().Select(p => p.TrimEnd('/', '\\').Split('/', '\\').Last()).ToList();
                return s;
            }
            case "webSearch":
                return Step("globe", $"Searched the web: {raw.Str("query") ?? ""}", "web");
            case "imageView":
            {
                var s = Step("photo", "Looked at an image", "image");
                if (raw.Str("path") is { } path) s.Images = [path];
                return s;
            }
            case "collabAgentToolCall":
            {
                var states = raw.Obj("agentsStates") ?? [];
                switch (raw.Str("tool") ?? "")
                {
                    case "spawnAgent":
                    {
                        var s = Step("person.badge.plus", "Started a helper agent", "sub-agent");
                        s.Details = new[] { raw.Str("model") ?? "", raw.Str("prompt") ?? "" }.Where(d => d.Length > 0).ToList();
                        return s;
                    }
                    case "wait":
                    {
                        var s = Step("person.2", $"Waited for {Math.Max(states.Count, 1)} helper agent{(states.Count > 1 ? "s" : "")}", "sub-agent");
                        s.Result = string.Join("\n\n", states.Select(a => a.Value.Str("message")).OfType<string>());
                        return s;
                    }
                    default:
                        return Step("person.2", "Worked with helper agents", "sub-agent");
                }
            }
            case "contextCompaction":
                return Step("arrow.triangle.2.circlepath", "Summarized the conversation so far");
            default:
                return null;
        }
    }
}
