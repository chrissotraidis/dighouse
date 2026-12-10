using System.Text.Json.Nodes;

namespace Dighouse;

/// The one thing the window is showing.
public enum Route { Home, Chat, NewProject, Toolbox, Settings }

public enum PaneLayout { Chat, Split, Workspace }

public static class PaneLayouts
{
    public static readonly PaneLayout[] All = [PaneLayout.Chat, PaneLayout.Split, PaneLayout.Workspace];
    public static string Name(this PaneLayout layout) => layout switch { PaneLayout.Chat => "Chat only", PaneLayout.Split => "Chat and workspace", _ => "Workspace only" };
    public static string Icon(this PaneLayout layout) => layout switch { PaneLayout.Chat => "bubble.left", PaneLayout.Split => "rectangle.split.2x1", _ => "map" };
    public static string Key(this PaneLayout layout) => layout.ToString().ToLowerInvariant();
    public static PaneLayout Named(string? key) => All.FirstOrDefault(l => l.Key() == key, PaneLayout.Split);
}

public enum WorkTab { Map, Records, Notes, Sources, Data }

public enum SettingsSection { Account, Data, Look, Tools, Runs, About }

public static class SettingsSections
{
    public static string Title(this SettingsSection section) => section switch
    {
        SettingsSection.Account => "Account and models", SettingsSection.Data => "Data and keys", SettingsSection.Look => "How it looks",
        SettingsSection.Tools => "Tools", SettingsSection.Runs => "How it runs", _ => "About",
    };

    public static readonly SettingsSection[] All = Enum.GetValues<SettingsSection>();
}

/// What the whole app is doing: which page shows, what the person chose, and the actions the pages share.
/// The Swift twin is AppState.swift. It holds no screens: the Windows screens watch it, as the Mac's do.
public sealed partial class AppState : Observable
{
    public Setup Setup { get; } = new();
    public Engine Engine { get; } = new();
    public ProjectStore Store { get; }
    public ClaudeHarness Claude { get; } = new();
    public ChatModel Chat { get; } = new();

    Route route = Route.Home;
    bool onboarded = Settings.Shared.Bool("onboarded"), showWelcome, starting = true, sidebarVisible = true, sidebarPeek, findingChat, jumping;
    bool searchesFromClaude = Settings.Shared.Bool("searchesFromClaude");
    string textSize = Settings.Shared.String("textSize") ?? "standard";
    string look = Settings.Shared.String("look") ?? "Earth";
    string? sizeNote, modelID = Settings.Shared.String("model"), effort = Settings.Shared.String("effort"), toolboxDetail;
    PaneLayout layout = PaneLayouts.Named(Settings.Shared.String("layout"));
    double chatWidth = Settings.Shared.Number("chatWidth") ?? 440, sidebarWidth = Settings.Shared.Number("sidebarWidth") ?? 256;
    WorkTab tab = WorkTab.Map;
    SettingsSection settingsSection = SettingsSection.Account;
    List<ToolServer> toolServers = Settings.Shared.Decode<List<ToolServer>>("toolServers") ?? [];
    string userName = Settings.Shared.String("userName") ?? Paths.FullName;

    public Route Route { get => route; set => Set(ref route, value); }
    public bool Onboarded { get => onboarded; private set => Set(ref onboarded, value); }
    public bool ShowWelcome { get => showWelcome; set => Set(ref showWelcome, value); }
    public string TextSize
    {
        get => textSize;
        set { if (Set(ref textSize, value)) Settings.Shared.Set("textSize", value); }
    }
    /// The text size just chosen from the keyboard, shown for a moment at the top of the window.
    public string? SizeNote { get => sizeNote; set => Set(ref sizeNote, value); }
    /// The look by its name: Earth, Canopy or Graphite.
    public string Look
    {
        get => look;
        set { if (Set(ref look, value)) Settings.Shared.Set("look", value); }
    }
    public bool FindingChat { get => findingChat; set => Set(ref findingChat, value); }
    public bool Jumping { get => jumping; set => Set(ref jumping, value); }
    /// Searches are asked for in Claude Code, which has Dighouse's tools, by a person with Claude alone.
    public bool SearchesFromClaude
    {
        get => searchesFromClaude;
        set { if (Set(ref searchesFromClaude, value)) Settings.Shared.Set("searchesFromClaude", value); }
    }
    public bool Starting { get => starting; private set => Set(ref starting, value); }
    public bool SidebarVisible { get => sidebarVisible; set => Set(ref sidebarVisible, value); }
    public bool SidebarPeek { get => sidebarPeek; set => Set(ref sidebarPeek, value); }
    public WorkTab Tab { get => tab; set => Set(ref tab, value); }
    public SettingsSection SettingsSection { get => settingsSection; set => Set(ref settingsSection, value); }
    public PaneLayout Layout
    {
        get => layout;
        set { if (Set(ref layout, value)) Settings.Shared.Set("layout", value.Key()); }
    }
    public double ChatWidth
    {
        get => chatWidth;
        set { if (Set(ref chatWidth, value)) Settings.Shared.Set("chatWidth", value); }
    }
    public double SidebarWidth
    {
        get => sidebarWidth;
        set { if (Set(ref sidebarWidth, value)) Settings.Shared.Set("sidebarWidth", value); }
    }
    /// Where you are inside the Toolbox, for the top bar.
    public string? ToolboxDetail { get => toolboxDetail; set => Set(ref toolboxDetail, value); }
    /// The Toolbox's part on screen, kept in the setting the Mac uses (toolboxPart), so the top bar follows it.
    public string? ToolboxPart
    {
        get => Settings.Shared.String("toolboxPart");
        set { if (value == ToolboxPart) return; Settings.Shared.Set("toolboxPart", value); Changed(); }
    }
    public string? ModelID
    {
        get => modelID;
        set
        {
            if (!Set(ref modelID, value)) return;
            Settings.Shared.Set("model", value);
            // The last models picked, newest first, so switching back to a cheaper one is one click.
            if (value is not null) RecentModels = [.. new[] { value }.Concat(RecentModels.Where(m => m != value)).Take(5)];
            Changed(nameof(ModelName));
        }
    }
    public void PickModel(ModelInfo picked)
    {
        if (Chat.Active is { } id && id.StartsWith("claude-") != ModelInfo.ViaClaudeCode(picked.Id))
            Chat.NewChat(keepAttachments: true);
        ModelID = picked.Id;
    }

    public string? Effort
    {
        get => effort;
        set { if (Set(ref effort, value)) Settings.Shared.Set("effort", value); }
    }
    public string UserName
    {
        get => userName;
        set { if (Set(ref userName, value)) Settings.Shared.Set("userName", value); }
    }
    public string FirstName => UserName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
    public List<ToolServer> ToolServers
    {
        get => toolServers;
        set { toolServers = value; Settings.Shared.Encode("toolServers", value); Changed(); }
    }

    public List<ModelInfo> Models => [.. Engine.Account is not null ? Engine.Models : [], .. Claude.Ready ? ModelInfo.ClaudeCode : []];
    public ModelInfo? Model => Models.FirstOrDefault(m => m.Id == ModelID) ?? Models.FirstOrDefault(m => m.Id == Engine.DefaultModel) ?? Models.FirstOrDefault();
    public string ActiveHarnessName => ModelInfo.ViaClaudeCode(Model?.Id ?? "") ? "Claude Code" : "Codex";
    public bool TimedResearchAllowed => Engine.IsApiKey && !ModelInfo.ViaClaudeCode(Model?.Id ?? "");
    public int SpendCap => (int)(Settings.Shared.Number("spendCapUSD") ?? 5);
    public void SetSpendCap(int cap)
    {
        Keys.Write("spend_cap_usd", cap.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Settings.Shared.Set("spendCapUSD", (double)cap);
        Changed(nameof(SpendCap));
    }
    public string ModelName => Model?.Name ?? ModelID ?? Engine.DefaultModel ?? "Default model";
    public string? ActiveEffort
    {
        get
        {
            if (Model is not { Efforts.Count: > 0 } model) return null;
            if (Effort is { } chosen && model.Efforts.Contains(chosen)) return chosen;
            return model.DefaultEffort ?? model.Efforts[0];
        }
    }

    /// watch: look at the open project every two seconds, as the running app does.
    public AppState(bool watch = true)
    {
        Store = new ProjectStore(watch);
        route = Store.Current is null ? Route.Home : Route.Chat;
        Chat.Engine = Engine;
        Chat.Model = () => Model;
        Chat.ModelID = () => Model?.Id;
        Chat.Claude = Claude;
        Chat.SelectedThread = id =>
        {
            if (Claude.Find(id) is { } local) ModelID = local.Model;
            else if (ModelInfo.ViaClaudeCode(ModelID ?? "")) ModelID = Engine.Models.FirstOrDefault(m => m.IsDefault)?.Id ?? Engine.Models.FirstOrDefault()?.Id;
        };
        Claude.Notify = Notified;
        Claude.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ClaudeHarness.Ready)) ReconcileModels(); };
        Engine.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Engine.Account)) ReconcileModels();
            if (e.PropertyName == nameof(Engine.ToolsReady)) Changed(nameof(ModelReady));
        };
        Chat.OnUntitled = NameLater;
        // A run that ends, however it ends, leaves the research record up to date. No model is used.
        // When the person stopped it, the record also says which stage it was on.
        Chat.OnRunEnded = (thread, folder, stopped) =>
        {
            var stage = stopped ? Stage(thread).title : null;
            _ = Ended();

            async Task Ended()
            {
                await UpdateRecord(folder, stage);
                if (!stopped) SuggestWhereMissing(folder);
            }
        };
        Chat.OnGoalEnded = (thread, status) => _ = SearchEnded(thread, status);
        Chat.OnProjectMade = Store.Register;
        Chat.OnAreaSummarized = (thread, path) =>
        {
            // During a timed session each finished area gets its second opinions now, not when the session ends.
            if (thread == Settings.Shared.String("timedThread") && !File.Exists(Path.Combine(path, "private", "state", "test.json"))) AskSecondOpinions([path]);
        };
        Chat.Effort = () => Effort is { } chosen && Model?.Efforts.Contains(chosen) == true ? chosen : null;
        Chat.Instructions = Instructions;
        Chat.TimedInstructions = () =>
            Setup.Skill + $"\nThis is a timed research session, and its home is one project: {Store.Current?.Path ?? "the open project"}. Pass that path as the project argument to every dighouse tool. Name the project after the region you choose (name_project, with the region's box) before calibrating, and add every area you search to it with fetch_terrain and a short area name. Make no other search project; start_calibration makes its blind test as a project of its own, which is expected. Keep the session's record in this project: a run summary (write_summary) for each area."
            + " Do not record a second opinion yourself: Dighouse asks a different model for each area once you write its summary."
            + " Continue independently through the deadline. A check you cannot finish is noted as open, never a reason to stop. Before you leave an area, call suggest_decision on each find run_status lists under to_suggest (finds kept on the map need none), so a person only confirms or corrects. Record which decisions need a person.";
        Chat.OnToolFinished = (tool, args) =>
        {
            Store.ReloadIfChanged();
            if (tool is "view_tile" or "cut_section" or "flag_candidate" or "record_verdict" && args.Str("tile") is { } tile) Store.SelectedTile = tile;
            if (args.Str("candidate") is { } candidate && !candidate.Contains(',') && candidate != "all") Store.SelectedCandidate = candidate;
            // Follow the agent to web pages it reads. A page the person saved is a file name, so it stays put.
            if (tool == "read_source" && args.Str("url") is { } url && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                BrowserUrl = url;
        };
        Engine.OnNotification = Notified;
        Engine.OnServerRequest = (id, method, message) =>
        {
            // A second opinion's own short chat asks nothing of the person.
            if (message.Str("threadId") is { } thread && secondLooks.ContainsKey(thread))
                Engine.Respond(id, new JsonObject { ["action"] = "accept", ["content"] = new JsonObject() });
            else Chat.HandleRequest(id, method, message);
        };
        Store.FetchStatus = async root =>
        {
            if (!Engine.ToolsReady) return null;
            try { return ProjectStore.StatusFrom(await Engine.CallTool("run_status", new JsonObject { ["project"] = root })); }
            catch (EngineError) { return null; }
        };
        if (watch) _ = WatchRuns();
    }

    /// What every chat is told before the person's first message: the search guide, and where it is running.
    string Instructions()
    {
        const string shared = "Keep replies short and plain. Keep a plan for anything with more than two stages.";
        if (Store.Current is { } project)
        {
            return Setup.Skill + $"\n\nYou are running inside the Dighouse app. The open project folder is {project.Path}. "
                + "Pass that path as the project argument to every dighouse tool. "
                + "Write the search report (write_report) only in a whole search, when asked to report back; after a single step, "
                + "end with write_summary. "
                + "The person sees the map, the tiles and the records beside this chat, so do not paste images or file contents. "
                + "Do not record a second opinion yourself: the person asks a different model for it from the record. " + shared;
        }
        return Setup.Skill + "\n\nYou are running inside the Dighouse app and no project is open. Help the person choose "
            + "where to look, or answer their question. Once the chat has settled a place and a question, call suggest_project, "
            + "with what the chat read and the places it ruled out and why: "
            + "the person gets a Make this a project card, and pressing it makes the project and moves this chat into it. "
            + $"Projects go in {Paths.ProjectsHome}. Only if the person says they want to work out of their GitHub folder, "
            + "set work_in_github and tell them the folder the reply names; never choose it yourself. "
            + "If the person asked you to search a place or find things there, set search_now, so one press makes the project "
            + "and runs the whole search; size the place up first (survey_area) so the box has open data. "
            + "Call init_project yourself only when the person asks you to create the project; pass a new folder name and it "
            + $"goes inside {Paths.ProjectsHome}, then tell the person to open it from the card in the chat. " + shared;
    }

    /// Find the engine and the tools, then start the engine if everything is in place.
    public async Task Boot()
    {
        Starting = true;
        if (Keys.Read("spend_cap_usd").Length == 0) SetSpendCap(SpendCap);
        var quick = Setup.Restore();
        if (!quick) await Setup.Detect();
        // After an update the tools may need new parts. Fetch them without asking, since nothing else works until then.
        if (Onboarded && !Setup.ToolsReady && Setup.Uv is not null && Setup.ToolsSource is not null) await Setup.PrepareTools();
        Claude.Binary = Setup.Claude;
        Claude.PathEnv = Setup.Path;
        Claude.ToolsBinary = Setup.ToolsBinary;
        await Claude.Refresh();
        if (Setup.ToolsReady) await Engine.StartTools(Setup.ToolsBinary, Setup.Path);
        if (Setup.Codex is { } codex && Setup.ToolsReady)
        {
            await Engine.Start(codex, Setup.ToolsBinary, Setup.Path, ToolServers);
        }
        if (Engine.Ready || Claude.Ready)
        {
            ReconcileModels();
            if ((await Engine.Try("account/rateLimits/read")).Obj("rateLimits") is { } limits) Chat.UsageLeft = ChatModel.Left(limits);
            // After a restart, come back to the chat that was open.
            var open = Chat.Threads.Concat(Chat.GeneralThreads).FirstOrDefault(t => t.Id == Chat.Active);
            await Chat.Open(Store.Current?.Path);
            if (Store.Current is { } project) Store.Open(project);
            if (open is not null) await Chat.Select(open);
            if (Engine.IsApiKey) Chat.Timed.Restore();
            _ = Chat.PrefetchRecent();
            Arguments();
        }
        Starting = false;
        ReconcileModels();
        Changed(nameof(ModelReady));
        Changed(nameof(ModelName));
        // Started from what the last check found: check again now, for the next start and for Settings.
        if (quick)
        {
            await Setup.Detect();
            if (Claude.Binary != Setup.Claude)
            {
                Claude.Binary = Setup.Claude;
                Claude.PathEnv = Setup.Path;
                await Claude.Refresh();
            }
        }
    }

    /// For checks: -openPage settings (or toolbox, new, chat, welcome) opens that page at launch, -settingsPart picks the
    /// part of Settings, -hideSidebar YES hides the sidebar, and -openProject <folder> opens that project.
    void Arguments()
    {
        var given = Settings.Shared;
        if (given.Bool("hideSidebar")) SidebarVisible = false;
        if (SettingsSections.All.Where(s => s.Title() == given.String("settingsPart")).Cast<SettingsSection?>().FirstOrDefault() is { } part) SettingsSection = part;
        if (given.String("openProject") is { Length: > 0 } folder)
        {
            Store.Register(folder);
            if (Store.Projects.FirstOrDefault(p => p.Path == folder) is { } project)
            {
                Open(project);
                if (Enum.TryParse<WorkTab>(given.String("openTab"), out var which)) Tab = which;
            }
        }
        switch (given.String("openPage"))
        {
            case "settings": Show(Route.Settings); break;
            case "toolbox": Show(Route.Toolbox); break;
            case "new": StartProject(); break;
            case "chat": NewChat(); break;
            case "welcome": ShowWelcome = true; break;
        }
        // A scripted run (Dighouse.exe -startTimedResearch 120) starts a timed session on its own.
        // The argument lives only for this launch, so nothing is saved.
        if (given.Launch("startTimedResearch") is { } asked && int.TryParse(asked, out var minutes) && minutes > 0) StartTimedResearch(minutes);
    }

    // MARK: moving around

    public void GoHome()
    {
        SidebarPeek = false;
        Store.Close();
        Route = Route.Home;
        _ = Chat.Open(null);
    }

    /// Open a project, and with a chat given, show that chat once the project's chat list is open.
    public void Open(ProjectRef project, ChatThread? showing = null)
    {
        SidebarPeek = false;
        if (Route == Route.Home) Chat.Draft = "";   // what was typed on Home was for Home, not for this project's chat
        Store.Open(project);
        Route = Route.Chat;
        Tab = WorkTab.Map;
        _ = OpenChats(project.Path, showing);
        // Bring the research record up to date (and give an older project its method and history). No model is used.
        _ = UpdateRecord(project.Path);
    }

    async Task OpenChats(string? path, ChatThread? showing)
    {
        await Chat.Open(path);
        if (showing is not null) await Chat.Select(showing);
    }

    /// Rebuild a project's research record through the tools. It also says whether the project was handed over
    /// without its downloads, which the overview needs to know.
    public async Task UpdateRecord(string path, string? stoppedDuring = null)
    {
        if (!Engine.ToolsReady) return;
        var arguments = new JsonObject { ["project"] = path };
        if (stoppedDuring is not null) arguments["stopped_during"] = stoppedDuring;
        JsonObject? info;
        try { info = Json.ParseObject(await Engine.CallTool("document_project", arguments)); } catch (EngineError) { return; }
        if (info is not null && Store.Current?.Path == path) Store.ScreenedBefore = info.Bool("handed_over") == true ? info.Int("screened_before") ?? 0 : null;
    }

    public void OpenChat(ChatThread thread, ProjectRef? project)
    {
        SidebarPeek = false;
        if (Layout == PaneLayout.Workspace) Layout = PaneLayout.Split;
        Route = Route.Chat;
        // Coming back to the chat that is already open keeps what is on screen, including a run in progress.
        if (thread.Id == Chat.Active && project?.Path == Store.Current?.Path) return;
        _ = Switch();

        async Task Switch()
        {
            if (project?.Path != Store.Current?.Path)
            {
                if (project is not null) Store.Open(project); else Store.Close();
                await Chat.Open(project?.Path);
            }
            await Chat.Select(thread);
        }
    }

    /// New chat in the sidebar, the menu and the command list starts a chat in no project, wherever you are. A project's
    /// own row (and /new inside it) starts one in that project; the composer's Project menu moves an empty chat either way.
    public void NewChat(bool inProject = false)
    {
        SidebarPeek = false;
        if (Layout == PaneLayout.Workspace) Layout = PaneLayout.Split;
        if (!inProject && Store.Current is not null)
        {
            Store.Close();
            _ = Chat.Open(null);
        }
        else
        {
            Chat.NewChat();
        }
        Route = Route.Chat;
    }

    /// Where Settings was opened from, so the gear pressed again (or Escape) goes back there.
    Route beforeSettings = Route.Home;

    /// The Settings gear: opens Settings, and pressed again goes back where you were.
    public void ToggleSettings()
    {
        if (Route == Route.Settings) CloseSettings(); else Show(Route.Settings);
    }

    public void CloseSettings()
    {
        if (Route != Route.Settings) return;
        Route = beforeSettings == Route.Settings ? Route.Home : beforeSettings;
    }

    public void Show(Route page)
    {
        SidebarPeek = false;
        if (page == Route.Settings && Route != Route.Settings) beforeSettings = Route;
        // Toolbox in the sidebar always lands on a tab's first page, so it is a way back from any detail.
        if (page == Route.Toolbox) ToolboxDetail = null;
        Route = page;
    }

    /// Interactive chat works with either authenticated harness.
    public bool ModelReady => (Engine.Ready && Engine.Account is not null) || (Claude.Ready && Engine.ToolsReady);

    /// On a first run, fetch what is missing without a press: the engine, uv, then the tools, then start the engine so a
    /// sign-in can follow. A step that failed waits for its Try again in the checklist.
    public async Task GetReady()
    {
        // The check of this PC at launch has to finish first: before it has, the engine only looks missing.
        while (Starting) await Task.Delay(200);
        if (Setup.Codex is null && Setup.Claude is null && !Setup.EngineBusy && Setup.EngineProblem is null) await Setup.InstallEngine();
        // The Mac app carries uv inside it. A Windows copy that does not fetches it, as it fetches the engine.
        if (Setup.Uv is null && !Setup.UvBusy && Setup.UvProblem is null) await Setup.InstallUv();
        if (!Setup.ToolsReady && !Setup.ToolsBusy && Setup.Uv is not null && Setup.ToolsSource is not null && Setup.ToolsProblem is null)
            await Setup.PrepareTools();
        if (Setup.ToolsReady && !Starting && (!Engine.DirectToolsReady || (Setup.Codex is not null && !Engine.Running))) await Boot();
    }

    public void FinishOnboarding()
    {
        Onboarded = true;
        ShowWelcome = false;
        Settings.Shared.Set("onboarded", true);
    }

    /// The text size one step larger or smaller, from the keyboard, with a short note saying which.
    public void StepTextSize(int by)
    {
        var sizes = new[] { "small", "standard", "large", "larger", "largest" };
        var at = Math.Clamp(Array.IndexOf(sizes, TextSize) + by, 0, sizes.Length - 1);
        TextSize = sizes[at];
        SizeNote = "Text size: " + char.ToUpperInvariant(sizes[at][0]) + sizes[at][1..];
        var said = SizeNote;
        _ = Task.Delay(1400).ContinueWith(_ => OnHome(() => { if (SizeNote == said) SizeNote = null; }));
    }
}
