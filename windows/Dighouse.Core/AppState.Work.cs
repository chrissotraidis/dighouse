using System.Globalization;
using System.Text.Json.Nodes;

namespace Dighouse;

/// The work the pages share: making projects, the workflows, a whole search, and titles for chats.
public sealed partial class AppState
{
    PickerRequest? pickerRequest;
    ChatThread? renameRequest;
    ToolGuide.Workflow? previewing;
    string? reportShown, placeBusy, placeProblem, notesFile, decideFocus, surveysProblem, browserUrl;
    string notesPart = "record";
    bool testPicking, reviewing, surveysLoading;
    int? decideLimit;
    StartingPoint draftProject = StartingPoints.Own;
    List<Survey> surveys = [];
    List<string> recentModels = Settings.Shared.Strings("recentModels");

    /// Set to open the model list in the message box, on the model or on how hard it thinks.
    public PickerRequest? PickerRequest { get => pickerRequest; set => Set(ref pickerRequest, value); }
    /// Set to ask for a new name for a chat.
    public ChatThread? RenameRequest { get => renameRequest; set => Set(ref renameRequest, value); }
    /// A way to start, shown with what it will do before it starts.
    public ToolGuide.Workflow? Previewing { get => previewing; set => Set(ref previewing, value); }
    /// Whole searches running, by chat, with the project each is in.
    public Dictionary<string, string> Investigating { get; } = [];
    /// The search report on screen, when one has just been written.
    public string? ReportShown { get => reportShown; set => Set(ref reportShown, value); }
    /// The list of sites for a blind test is on screen.
    public bool TestPicking { get => testPicking; set => Set(ref testPicking, value); }
    /// A place typed on Home that is being looked up, and what went wrong with the last one.
    public string? PlaceBusy { get => placeBusy; set => Set(ref placeBusy, value); }
    public string? PlaceProblem { get => placeProblem; set => Set(ref placeProblem, value); }
    /// Which part of Notes shows (the record, or a file) and the file.
    public string NotesPart { get => notesPart; set => Set(ref notesPart, value); }
    public string? NotesFile { get => notesFile; set => Set(ref notesFile, value); }
    /// Decide is open, on one find when one is given, and over at most this many.
    public bool Reviewing { get => reviewing; set => Set(ref reviewing, value); }
    (string title, string path)? turning;
    /// A find's ground turned in 3D: its title and the grid of heights it is drawn from, while that view is open.
    public (string title, string path)? Turning { get => turning; set => Set(ref turning, value); }
    public string? DecideFocus { get => decideFocus; set => Set(ref decideFocus, value); }
    public int? DecideLimit { get => decideLimit; set => Set(ref decideLimit, value); }
    public StartingPoint DraftProject { get => draftProject; set => Set(ref draftProject, value); }
    public List<Survey> Surveys { get => surveys; private set { surveys = value; Changed(); } }
    public bool SurveysLoading { get => surveysLoading; private set => Set(ref surveysLoading, value); }
    public string? SurveysProblem { get => surveysProblem; private set => Set(ref surveysProblem, value); }
    /// The web page the agent is reading, shown beside the chat.
    public string? BrowserUrl { get => browserUrl; set => Set(ref browserUrl, value); }
    /// Models picked lately, newest first.
    public List<string> RecentModels
    {
        get => recentModels;
        set { recentModels = value; Settings.Shared.Encode("recentModels", value); Changed(); }
    }

    // MARK: moving around

    public void ShowNotes(string part, string? file = null)
    {
        NotesPart = part;
        NotesFile = file;
        Tab = WorkTab.Notes;
        Route = Route.Chat;
        if (Layout == PaneLayout.Chat) Layout = PaneLayout.Split;
    }

    public void ShowRecords(string? candidate = null)
    {
        if (candidate is not null) Store.SelectedCandidate = candidate;
        Tab = WorkTab.Records;
        Route = Route.Chat;
        if (Layout == PaneLayout.Chat) Layout = PaneLayout.Split;
    }

    /// The project's Data tab, beside its chat.
    public void ShowData()
    {
        Tab = WorkTab.Data;
        Route = Route.Chat;
        if (Layout == PaneLayout.Chat) Layout = PaneLayout.Split;
    }

    /// Open the Toolbox on its walk through one real search.
    public void ShowHow(int? stage = null)
    {
        if (stage is { } at) Settings.Shared.Set("tourStage", at);
        ToolboxPart = "How a search works";
        Show(Route.Toolbox);
    }

    // MARK: projects

    public void StartProject(StartingPoint? point = null)
    {
        SidebarPeek = false;
        DraftProject = point ?? StartingPoints.Own;
        Route = Route.NewProject;
    }

    public void StartProject(Survey survey)
    {
        // Catalog titles run long: "Perry Mesa, AZ: Ancient Agricultural Features…" becomes "Perry Mesa, AZ".
        var name = survey.Title.Split(':')[0].Trim();
        StartProject(new StartingPoint(survey.Id, StartingPoint.Kinds.Search, survey.Title, "", survey.Why, "OpenTopography", name,
            "Which built features show in this survey, and which of them are already published?",
            survey.Start.Select(Words.Plain).ToList()) { Dataset = survey.Id });
    }

    /// Create a project folder through the tools, so its layout always matches what they expect.
    /// Create the project and, unless told not to, start getting its terrain straight away, so a new project is never left empty.
    /// Made from a general chat, the chat moves into the project and stays on screen, and the person goes on from there.
    public async Task CreateProject(string name, string question, IReadOnlyList<double> box, bool fetch = true, StartingPoint? from = null, bool inGitHub = false)
    {
        if (inGitHub && Paths.GithubProblem is { } problem) throw new EngineError(problem);
        var path = FolderFor(name, inGitHub);
        await Engine.CallTool("init_project", new JsonObject
        {
            ["project"] = path, ["name"] = name, ["question"] = question,
            ["west"] = box[0], ["south"] = box[1], ["east"] = box[2], ["north"] = box[3],
        });
        Store.Register(path);
        if (from is { Chat: { } source })
        {
            // What the chat settled becomes the project's first records, committed before the chat moves in.
            try
            {
                await Engine.CallTool("start_from_chat", new JsonObject
                {
                    ["project"] = path, ["chat_title"] = from.Title, ["why_here"] = from.WhyHere ?? "",
                    ["sources"] = new JsonArray(from.Sources.Select(s => (JsonNode)s).ToArray()),
                    ["ruled_out"] = new JsonArray(from.RuledOut.Select(s => (JsonNode)s).ToArray()), ["conversation"] = from.Conversation ?? "",
                });
            }
            catch (EngineError) { }
            // The chat stays on screen, and the project starts on its ground in that chat, as any new project does.
            var next = from.SearchNow ? "full" : "terrain";
            if (await Carry(source, path) && fetch && ToolGuide.Workflows.FirstOrDefault(w => w.Id == next) is { } first) Run(first);
            return;
        }
        if (Store.Projects.FirstOrDefault(p => p.Path == path) is { } project) Open(project);
        if (fetch && ToolGuide.Workflows.FirstOrDefault(w => w.Id == "terrain") is { } flow)
        {
            await Task.Delay(400);   // let the project's chat list open first
            Run(flow);
        }
    }

    /// The folder a new project of this name would get: in the Dighouse folder, or in the GitHub folder when the person
    /// asked, with a number added if the name is taken. A folder already there is never reused.
    public static string FolderFor(string name, bool inGitHub)
    {
        var home = inGitHub ? Paths.GithubHome : Paths.ProjectsHome;
        var slug = string.Join("-", new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray())
            .Split('-', StringSplitOptions.RemoveEmptyEntries));
        var stem = slug.Length == 0 ? "project" : slug;
        var path = Path.Combine(home, stem);
        for (var n = 2; Directory.Exists(path) || File.Exists(path); n++) path = Path.Combine(home, $"{stem}-{n}");
        return path;
    }

    /// Move a general chat into a project and open the project with the chat on screen. Returns whether it moved.
    public async Task<bool> Carry(string source, string path)
    {
        Store.Register(path);
        ChatThread? moved = null;
        string? problem = null;
        var name = Store.Projects.FirstOrDefault(p => p.Path == path)?.Name;
        try { moved = await Chat.Move(source, path, name); } catch (EngineError error) { problem = error.Message; }
        if (Store.Projects.FirstOrDefault(p => p.Path == path) is { } project)
        {
            SidebarPeek = false;
            Store.Open(project);
            Route = Route.Chat;
            Tab = WorkTab.Map;
            await Chat.Open(path);
            if (moved is not null) await Chat.Select(moved);
            _ = UpdateRecord(path);
        }
        if (problem is not null) Chat.Note($"The project is ready, but the chat could not be moved into it: {problem}. It is still under Chats.");
        return moved is not null;
    }

    /// Bring the general chat on screen into a project it made (the agent's init_project), with the chat as its first record.
    public void BringChat(string path)
    {
        if (Store.Current is not null || Chat.Active is not { } id)
        {
            Store.Register(path);
            if (Store.Projects.FirstOrDefault(p => p.Path == path) is { } project) Open(project);
            return;
        }
        var title = Chat.GeneralThreads.FirstOrDefault(t => t.Id == id)?.Title ?? "Chat";
        var conversation = ProjectOffer.Conversation(Chat.Items);
        _ = Bring();

        async Task Bring()
        {
            try { await Engine.CallTool("start_from_chat", new JsonObject { ["project"] = path, ["chat_title"] = title, ["conversation"] = conversation }); }
            catch (EngineError) { }
            await Carry(id, path);
        }
    }

    /// Start a project near a spot clicked on the coverage map: New project opens with its map on that region.
    public void StartProject(double lat, double lon)
    {
        StartProject(new StartingPoint($"near-{Words.Plain(lat)},{Words.Plain(lon)}", StartingPoint.Kinds.Own, "", "", "", "", "", "", ["", "", "", ""]) { Look = [lat, lon, 3] });
    }

    /// Start a project at a place typed by name: the New project page opens with the place looked up and the area set.
    public void StartProjectAt(string place)
    {
        var name = place.Trim();
        if (name.Length == 0) return;
        StartProject(new StartingPoint("typed-" + name, StartingPoint.Kinds.Own, name, "", "", "", name,
            $"What built features show in the ground at {name}, and which of them are already published?", ["", "", "", ""]) { Search = name });
    }

    /// Make a project from the general chat on screen. With the agent's offer, the New project page opens filled in
    /// from it, and the chat moves into the project once the person makes it. Without one, the agent is asked for an
    /// offer, which shows as a card in the chat. An empty chat just opens New project.
    public void MakeProject(ProjectOffer? offer = null)
    {
        if (Store.Current is not null) return;
        if (Chat.Active is not { } id || !Chat.Items.Any(i => i.Kind == ChatItem.Kinds.User)) { StartProject(); return; }
        var title = Chat.GeneralThreads.FirstOrDefault(t => t.Id == id)?.Title ?? "Chat";
        // A chat that already made a project (the agent's init_project) moves into that one rather than making another.
        if (offer is null && Chat.Items.LastOrDefault(i => i.ProjectPath is not null)?.ProjectPath is { } made && File.Exists(Path.Combine(made, "PROJECT.md")))
        {
            BringChat(made);
            return;
        }
        offer ??= ProjectOffer.From(Chat.Items.LastOrDefault(i => i.Tool == "suggest_project" && i.State == ChatItem.States.Done)?.Result);
        if (offer is null)
        {
            Ask("Offer this chat as a project: call suggest_project with a name, the question, why this area, and a box under "
                + "6 square km, from what we have settled. If the place or the question is not settled yet, ask me for what is missing.");
            return;
        }
        var purpose = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(offer.Purpose);
        StartProject(new StartingPoint($"chat-{id}-{Guid.NewGuid()}", StartingPoint.Kinds.Chat, title, offer.Place, "", "", offer.Name, offer.Question,
            offer.Box is { } box ? box.Select(n => n.ToString("F5", CultureInfo.InvariantCulture)).ToList() : ["", "", "", ""])
        {
            Search = offer.Box is null && offer.Place.Length > 0 ? offer.Place : null, Chat = id,
            WhyHere = string.Join("\n\n", new[] { purpose, offer.WhyHere, offer.Feasibility }.Where(s => s.Length > 0)),
            Sources = offer.Sources, RuledOut = offer.RuledOut, Conversation = ProjectOffer.Conversation(Chat.Items),
            InGitHub = offer.InGitHub, SearchNow = offer.SearchNow,
        });
    }

    /// The next part of the search for the open project, or null when nothing is ready or a run is going.
    public ToolGuide.Workflow? NextStep
    {
        get
        {
            if (Store.Current is not { } project || Chat.Live.Count > 0 || SecondLookBusy is not null) return null;
            // A blind test that has been scored is finished: its finds are scored, not decided.
            if (Store.IsBlindTest && File.Exists(Path.Combine(project.Path, "private", "state", "score.json"))) return null;
            string[] order = Store.Status.Tiles == 0 ? ["terrain"] : ["screen", "check", "second", "prior", "decide"];
            // Once every find has been decided, the search is done; nothing is next.
            if (Store.Candidates.Count > 0 && Store.Tally.Open == 0) return null;
            return order.Select(id => ToolGuide.Workflows.FirstOrDefault(w => w.Id == id)).OfType<ToolGuide.Workflow>().FirstOrDefault(w => State(w).ready);
        }
    }

    /// Open a project folder the person chose: one from before, or one someone shared.
    public void OpenFolder(string folder)
    {
        Store.Register(folder);
        if (Store.Projects.FirstOrDefault(p => p.Path == folder) is { } project) Open(project);
    }


    public async Task LoadSurveys()
    {
        if (!Engine.ToolsReady || SurveysLoading || Surveys.Count > 0) return;
        SurveysLoading = true;
        SurveysProblem = null;
        try
        {
            var text = await Engine.CallTool("open_surveys", []);
            Surveys = Engine.Rows(text).Select(row =>
            {
                if (row.Str("title") is not { } title || row.Num("west") is not { } w || row.Num("south") is not { } s || row.Num("east") is not { } e
                    || row.Num("north") is not { } n || row.Str("id") is not { } id) return null;
                var start = (row.At("checked_start") as JsonArray)?.Select(x => x.Num()).OfType<double>().ToList();
                if (start is not { Count: 4 }) return null;
                return new Survey(id, title, row.Str("collected") ?? "", row.Str("why") ?? "", row.Str("landing_page") ?? "", [w, s, e, n], start);
            }).OfType<Survey>().ToList();
        }
        catch (EngineError error) { SurveysProblem = error.Message; }
        SurveysLoading = false;
    }

    // MARK: workflows

    /// Whether a workflow can run now, and a short note on where it stands.
    public (bool ready, string note) State(ToolGuide.Workflow flow)
    {
        if (flow.Scope != ToolGuide.Scope.Project) return (true, "");
        if (Store.Current is null) return (false, "Needs a project");
        if (flow.Id == "full" && RunningSearch is not null) return (false, "Running now");
        var (s, all, t) = (Store.Status, Store.Candidates, Store.Tally);
        static string Count(int n, string noun) => n == 0 ? "Done" : $"{n} {noun}";
        switch (flow.Id)
        {
            case "terrain": return (true, s.Tiles > 0 ? "Done" : "");
            case "screen": return (s.Unscreened > 0, s.Tiles == 0 ? "Needs the ground" : Count(s.Unscreened, "tiles left"));
            case "check": return (t.ToCheck > 0, all.Count == 0 ? "Needs finds" : Count(t.ToCheck, "to check"));
            case "second":
                var models = SecondOpinionModels;
                if (t.ToAsk > 0 && models.Count == 0 && SecondModelID is not null) return (false, "No second model answers");
                return (t.ToAsk > 0 && models.Count > 0, all.Count == 0 ? "Needs finds" : models.Count == 0 ? "Choose a second model" : Count(t.ToAsk, "to ask"));
            case "prior": return (t.ToSearch > 0, all.Count == 0 ? "Needs finds" : Count(t.ToSearch, "to search"));
            case "decide":
                var unprepared = t.Unprepared;   // finds kept on the map need no suggestion
                return (unprepared > 0, all.Count == 0 ? "Needs finds" : t.Open == 0 ? "All decided" : unprepared == 0 ? "Prepared" : $"{unprepared} to prepare");
            case "report": return (t.ReportReady > 0, t.ReportReady == 0 ? "Needs a decided find" : $"{t.ReportReady} ready");
            default: return (true, "");
        }
    }

    /// From a card: show what a way to start will do, so nothing begins until Start is pressed. The map needs no asking.
    public void Preview(ToolGuide.Workflow flow)
    {
        if (!State(flow).ready) return;
        if (flow.Id == "choose") Run(flow); else Previewing = flow;
    }

    public void Run(ToolGuide.Workflow flow)
    {
        if (!State(flow).ready) return;
        // Choosing a place is done on the map, not in a chat.
        if (flow.Id == "timed-research") { Previewing = flow; return; }
        if (flow.Id == "choose") { StartProject(); return; }
        if (flow.Scope == ToolGuide.Scope.General && Store.Current is not null) Store.Close();
        if (flow.Id == "second")
        {
            if (!DirectOpinions && !Engine.IsApiKey) { Chat.Note("Choose a local model or an API key for bulk second opinions."); return; }
            SecondLookQueue = ProjectStore.WorthAsking(Store.Candidates);
            ShowRecords(SecondLookQueue.FirstOrDefault());
            NextSecondLook();
        }
        else if (flow.Scope == ToolGuide.Scope.General && (Chat.Project is not null || Route != Route.Chat))
        {
            // From a project, or from Home, the Toolbox or Settings, a workflow that needs no project starts a chat of its own.
            Route = Route.Chat;
            _ = Start();

            async Task Start()
            {
                await Chat.Open(null);
                await Chat.Send(flow.Prompt, flow.Title);
            }
        }
        else if (flow.Id == "full")
        {
            // A whole search runs as a goal, so the engine keeps taking turns until the report is written.
            Route = Route.Chat;
            if (Layout == PaneLayout.Workspace) Layout = PaneLayout.Split;
            Chat.NewChat();
            var path = Store.Current?.Path;
            _ = Search();

            async Task Search()
            {
                var start = Chat.SetGoal(flow.Prompt, flow.Title);
                // Claude streams a whole interactive search in a single CLI turn.
                if (Chat.Active is { } claudeId && claudeId.StartsWith("claude-") && path is not null)
                {
                    Investigating[claudeId] = path;
                    Changed(nameof(Investigating));
                }
                await start;
                // The goal's first turn can start a moment after the goal is set; the chat that holds the goal runs the search.
                if (Chat.Active is { } id && path is not null && (Chat.Running || Chat.Goals.Contains(id))) { Investigating[id] = path; Changed(nameof(Investigating)); }
            }
        }
        else
        {
            Ask(flow.Prompt, flow.Title);
        }
    }

    /// Start one of the workflows by its id.
    public void RunWorkflow(string id)
    {
        if (ToolGuide.Workflows.FirstOrDefault(w => w.Id == id) is { } flow) Run(flow);
    }

    /// A timed session works inside one project of its own: made here, empty, then named by the agent after the region
    /// it chooses, with every area it searches added to it. Its chat lives in that project.
    public void StartTimedResearch(int minutes)
    {
        if (minutes <= 0 || ToolGuide.Workflows.FirstOrDefault(w => w.Id == "timed-research") is not { } flow) return;
        if (!TimedResearchAllowed)
        {
            Previewing = null;
            Route = Route.Chat;
            Chat.Note("Unattended timed searches need an OpenAI API key, so they do not put a ChatGPT plan at risk. Use Pick a place or a chat while you watch, or switch to an API key in Settings.");
            return;
        }
        if (Chat.UsageLeft is { } left && left < TimedResearch.UsageFloor)
        {
            Previewing = null;
            Route = Route.Chat;
            Chat.Note($"Only {left}% of the account's usage is left, so a session would stop almost at once. Try again after it resets.");
            return;
        }
        Previewing = null;
        Route = Route.Chat;
        if (Layout == PaneLayout.Workspace) Layout = PaneLayout.Split;
        var end = DateTimeOffset.Now.AddMinutes(minutes);
        _ = Start();

        async Task Start()
        {
            var name = "Find something, " + DateTime.Now.ToString("MMM d", CultureInfo.CurrentCulture);
            var path = FolderFor(name, false);
            try
            {
                await Engine.CallTool("init_project", new JsonObject
                {
                    ["project"] = path, ["name"] = name, ["question"] = "Chosen once the agent picks a region.",
                    ["west"] = 0, ["south"] = 0, ["east"] = 0, ["north"] = 0,
                });
            }
            catch (EngineError error)
            {
                var tools = error.Message.Contains("mcp", StringComparison.OrdinalIgnoreCase);
                Chat.Note(tools ? "The archaeology tools did not start, so the session could not begin. Restart Dighouse; if it happens again, Settings shows what went wrong."
                                : $"The session's project could not be made: {error.Message}");
                return;
            }
            Store.Register(path);
            if (Store.Projects.FirstOrDefault(p => p.Path == path) is not { } project) return;
            Store.Open(project);
            Tab = WorkTab.Map;
            await Chat.Open(path);
            var objective = flow.Prompt + " The deadline is " + end.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)
                + ". Save progress after every pass, including the next action and the strongest competing area. Use the existing session records after any interruption.";
            await Chat.SetGoal(objective, flow.Title, end);
            TimedResearch.MarkClose(path, TimedResearch.Closing(end));
            if (Chat.Active is { } id)
            {
                Settings.Shared.Set("timedThread", id);
                Settings.Shared.Set("timedProject", path);
                Settings.Shared.Set("timedStart", DateTimeOffset.Now.ToUnixTimeMilliseconds() / 1000.0);
            }
        }
    }

    /// Show the running timed session's chat.
    public void ShowTimedSession()
    {
        if (Settings.Shared.String("timedThread") is not { } id) return;
        // A session runs in a project of its own.
        if (Settings.Shared.String("timedProject") is { } path && Store.Projects.FirstOrDefault(p => p.Path == path) is { } project)
        {
            OpenChat(Chat.Chats(path).FirstOrDefault(t => t.Id == id) ?? new ChatThread(id, "Find something"), project);
            return;
        }
        Store.Close();
        Route = Route.Chat;
        _ = Show();

        async Task Show()
        {
            await Chat.Open(null);
            for (var i = 0; i < 50 && !Chat.GeneralThreads.Any(t => t.Id == id); i++) await Task.Delay(100);
            if (Chat.GeneralThreads.FirstOrDefault(t => t.Id == id) is { } thread) await Chat.Select(thread);
        }
    }

    // MARK: find and report back

    /// The whole search running in the open project, if there is one: the chat it runs in.
    public string? RunningSearch
    {
        get
        {
            if (Store.Current?.Path is not { } path) return null;
            // A goal takes turn after turn, so it counts as running between turns too.
            foreach (var (thread, folder) in Investigating)
                if (folder == path && (Chat.Goals.Contains(thread) || Chat.Live.ContainsKey(thread))) return thread;
            return null;
        }
    }

    /// The stage a run is on: from the last tool its agent called, or else from what the project still lacks.
    public (int number, string title, string icon) Stage(string thread)
    {
        // Until every tile has been looked at, the project's own state says the stage: the agent often reads a source
        // while the ground downloads, and that is not the search being on stage 4. After that, the stage only moves forward,
        // so going back to cut another slice does not step it back.
        var index = Store.Tiles.Count == 0 ? 0 : Store.Tiles.Any(t => t.Status == "unscreened") ? 1 : 2;
        if (index == 2 && Chat.Furthest.TryGetValue(thread, out var reached)) index = Math.Max(index, reached);
        return (index + 1, ToolGuide.Stages[index].Title, ToolGuide.Stages[index].Icon);
    }

    /// The newest search report in the open project.
    public string? LatestReport
    {
        get
        {
            if (Store.Current?.Path is not { } root || !Directory.Exists(Path.Combine(root, "reports"))) return null;
            return Directory.GetFiles(Path.Combine(root, "reports"), "*-search-report.md").Order(StringComparer.Ordinal).LastOrDefault();
        }
    }

    /// Find and report back from a place typed by name: look it up, make a project around it, and start the whole search.
    public void Investigate(string place)
    {
        var name = place.Trim();
        if (name.Length == 0 || PlaceBusy is not null || ToolGuide.Workflows.FirstOrDefault(w => w.Id == "full") is not { } flow) return;
        PlaceBusy = name;
        PlaceProblem = null;
        _ = Find();

        async Task Find()
        {
            try
            {
                var found = Engine.Rows(await Engine.CallTool("find_place", new JsonObject { ["query"] = name }));
                if (found.FirstOrDefault() is not { } first || first.Num("lat") is not { } lat || first.Num("lon") is not { } lon)
                {
                    PlaceProblem = $"No place called {name} was found. Add the region or country, or pick the area on the map.";
                    return;
                }
                // A square 600 m across around the place: nine tiles or so, which a first search finishes in minutes.
                double north = 300 / 110_540.0, east = 300 / (111_320.0 * Math.Max(Math.Cos(lat * Math.PI / 180), 0.2));
                double[] box = [lon - east, lat - north, lon + east, lat + north];
                // Make sure open data covers the place before a project is made and the model spends time on it.
                var data = Engine.Rows(await Engine.CallTool("find_data", new JsonObject { ["west"] = box[0], ["south"] = box[1], ["east"] = box[2], ["north"] = box[3] }));
                if (!data.Any(d => d.At("id") is not null && d.Bool("needs_token") != true))
                {
                    var where = first.Str("name") is { } full ? string.Join(",", full.Split(',').Take(2)) : name;
                    if (data.Any(d => d.Strs("errors").Count > 0))
                        PlaceProblem = $"The open catalogs did not all answer, so Dighouse could not tell what covers {where}. Try again in a minute.";
                    else if (data.Any(d => d.Bool("needs_token") == true))
                        PlaceProblem = $"{where} is covered only by data that needs a free token. Paste it in Settings, Data and keys, then try again.";
                    else
                        PlaceProblem = $"No open lidar or sonar Dighouse reads covers {where}. How it works, on Home, shows where it can look; you can also give the agent your own ground model.";
                    return;
                }
                await CreateProject(name, $"What built features show in the ground at {name}, and which of them are already published?", box, fetch: false);
                Chat.Draft = "";
                await Task.Delay(400);   // let the project's chat list open first
                Run(flow);
            }
            catch (EngineError error) { PlaceProblem = error.Message; }
            finally { PlaceBusy = null; }
        }
    }

    /// A whole search's goal has stopped being worked on. Unless the person stopped it, report what there is.
    async Task SearchEnded(string thread, string status)
    {
        // A timed session that is over (its timer gone, its goal no longer worked on): every find it made gets a second
        // opinion, since the agent may not record one itself and the person should not have to ask project by project.
        if (thread == Settings.Shared.String("timedThread") && status != "active" && Chat.Timed.Model(thread) is null)
        {
            Settings.Shared.Remove("timedThread");
            Settings.Shared.Remove("timedProject");
            var start = Settings.Shared.Number("timedStart") ?? 0;
            var touched = Store.Projects.Select(p => p.Path).Where(path =>
                new[] { Path.Combine(path, "candidates"), Path.Combine(path, "PROJECT.md") }.Any(f => (ProjectStore.Modified(f) ?? 0) >= start)
                && !File.Exists(Path.Combine(path, "private", "state", "test.json"))).ToList();
            if (touched.Count > 0)
            {
                var s = touched.Count == 1 ? "" : "s";
                Chat.Note($"The session is over. Dighouse is asking for second opinions on the open finds in {touched.Count} project{s}.");
                Notify.Say("The session is over", $"It searched {touched.Count} project{s}. Second opinions are being asked for.");
                AskSecondOpinions(touched);
            }
            return;
        }
        if (!Investigating.Remove(thread, out var folder) || status == "paused") return;
        Changed(nameof(Investigating));
        if (status != "complete" && Chat.Active == thread)
        {
            var why = status switch { "usageLimited" => "the account's usage ran out", "budgetLimited" => "it reached its limit", _ => "the agent could not go on" };
            Chat.Note($"The search stopped before it finished: {why}. The report covers what was done up to here.");
        }
        Store.ReloadIfChanged();
        // The second look has to come from a different model, so Dighouse asks for it itself, then writes the report.
        if ((Engine.IsApiKey || DirectOpinions) && Store.Current?.Path == folder && SecondOpinionModels.Count > 0 && ToolGuide.Workflows.FirstOrDefault(w => w.Id == "second") is { } flow && State(flow).ready)
        {
            ReportAfterLooks = folder;
            Run(flow);
        }
        else
        {
            await WriteReport(folder);
        }
    }

    /// When the last second look is back, write the report that was waiting for it.
    void AfterSecondLooks()
    {
        if (SecondLookBusy is not null || SecondLookQueue.Count > 0 || ReportAfterLooks is not { } path) return;
        ReportAfterLooks = null;
        _ = WriteReport(path);
    }

    /// Rebuild the search report from the project's records and show it, when its project is the one open.
    /// The agent's own advice in it is kept.
    public async Task WriteReport(string path)
    {
        if (!Engine.ToolsReady) return;
        string? file;
        try { file = Json.ParseObject(await Engine.CallTool("write_report", new JsonObject { ["project"] = path })).Str("written"); }
        catch (EngineError) { return; }
        if (file is null) return;
        Notify.Say("The search report is ready", Store.Projects.FirstOrDefault(p => p.Path == path)?.Name ?? "A project");
        Store.ReloadIfChanged();
        if (Store.Current?.Path == path)
        {
            Tab = WorkTab.Map;
            ReportShown = Path.Combine(path, file);
        }
    }

    /// Put a request in the message box of a new chat, for the person to change or send.
    /// The chat belongs to the open project when there is one, since most requests are about it.
    /// An example says what it is ("A request to try with Gmail"): the message box then says so, and the text does not
    /// follow the person into another chat.
    public void Draft(string text, string? about = null)
    {
        SidebarPeek = false;
        Route = Route.Chat;
        if (Layout == PaneLayout.Workspace) Layout = PaneLayout.Split;
        _ = Place();

        async Task Place()
        {
            if (Store.Current is null) await Chat.Open(null); else Chat.NewChat();
            Chat.Draft = text;
            Chat.Example = about is null ? null : (about, text);
        }
    }

    /// Ask a question that belongs to no project, in a new general chat.
    public void AskGeneral(string text)
    {
        SidebarPeek = false;
        Route = Route.Chat;
        _ = Send();

        async Task Send()
        {
            if (Store.Current is not null) Store.Close();
            await Chat.Open(null);
            await Chat.Send(text);
        }
    }

    /// Send a message to the agent, making sure the chat is on screen.
    public void Ask(string text, string? title = null)
    {
        SidebarPeek = false;
        Route = Route.Chat;
        if (Layout == PaneLayout.Workspace) Layout = PaneLayout.Split;
        _ = Chat.Send(text, title);
    }

    // MARK: a person's decisions

    /// Record the person's own decision on a candidate.
    public async Task Decide(Candidate c, string status, string reason)
    {
        if (Store.Current is not { } project) return;
        await Engine.CallTool("set_status", new JsonObject { ["project"] = project.Path, ["candidate"] = c.Id, ["status"] = status, ["decided_by"] = UserName, ["reason"] = reason });
        Store.ReloadIfChanged();
    }

    /// Record the person's decisions on many finds at once: one call, one commit, each with its own reason.
    public async Task DecideMany(IReadOnlyList<(Candidate find, string status, string reason)> items)
    {
        if (Store.Current is not { } project || items.Count == 0) return;
        await Engine.CallTool("decide_many", new JsonObject
        {
            ["project"] = project.Path, ["decided_by"] = UserName,
            ["decisions"] = new JsonArray(items.Select(i => (JsonNode)new JsonObject { ["candidate"] = i.find.Id, ["status"] = i.status, ["reason"] = i.reason }).ToArray()),
        });
        Store.ReloadIfChanged();
    }

    /// Take back the person's last decision on a find.
    public async Task UndoDecision(string id)
    {
        if (Store.Current is not { } project) return;
        await Engine.CallTool("undo_decision", new JsonObject { ["project"] = project.Path, ["candidate"] = id, ["by"] = UserName });
        Store.ReloadIfChanged();
    }

    /// Record what happened to a lead: sent, answered_known, answered_new, visited, or undo.
    public async Task LeadProgress(string id, string step, string note)
    {
        if (Store.Current is not { } project) return;
        await Engine.CallTool("lead_progress", new JsonObject { ["project"] = project.Path, ["candidate"] = id, ["step"] = step, ["by"] = UserName, ["note"] = note });
        Store.ReloadIfChanged();
    }

    /// A person asks to decide a measured rise kept on the map.
    public async Task RaiseRise(string id)
    {
        if (Store.Current is not { } project) return;
        await Engine.CallTool("raise_rise", new JsonObject { ["project"] = project.Path, ["candidate"] = id, ["by"] = UserName });
        Store.ReloadIfChanged();
    }

    /// Open Decide, on one find when it is given.
    public void OpenDecide(string? id = null, int? limit = null)
    {
        DecideFocus = id;
        DecideLimit = limit;
        Reviewing = true;
    }

    /// A short Decide session: the strongest twenty finds that need a person.
    public const int ShortSession = 20;

    /// Open a project, and Decide on it once its finds are read: a large project is read in the background, and
    /// Decide opened before that said nothing waited.
    public void DecideIn(ProjectRef project, string? id = null, int? limit = null)
    {
        Open(project);
        _ = Wait();

        async Task Wait()
        {
            for (var i = 0; i < 150; i++)
            {
                if (Store.Current?.Path == project.Path && Store.Candidates.Count > 0 && (id is null || Store.Candidate(id) is not null)) break;
                await Task.Delay(100);
            }
            if (Store.Current?.Path == project.Path) OpenDecide(id, limit);
        }
    }

    /// Projects whose finds the agent was already asked to suggest decisions for, this session.
    readonly HashSet<string> suggestedFor = [];

    /// After a run leaves finds with no suggestion, ask the agent for them once, so the person starts from a suggestion
    /// rather than seventeen blank records. Not for blind tests, which are scored, and not while anything else runs.
    public void SuggestWhereMissing(string folder)
    {
        _ = Later();

        async Task Later()
        {
            await Task.Delay(2000);
            if (Store.Current?.Path != folder || Store.IsBlindTest || suggestedFor.Contains(folder) || Chat.Live.Count > 0 || Chat.Goals.Count > 0
                || SecondLookBusy is not null || SecondLookQueue.Count > 0 || ReportAfterLooks is not null
                || !Store.Candidates.Any(c => c.Waiting && c.Suggestion is null)
                || ToolGuide.Workflows.FirstOrDefault(w => w.Id == "decide") is not { } flow || !State(flow).ready) return;
            suggestedFor.Add(folder);
            Run(flow);
        }
    }

    // MARK: names for chats

    readonly List<(string chat, string text)> titleQueue = [];
    readonly Dictionary<string, string> titleJobs = [], titleReplies = [];
    readonly HashSet<string> titled = [];

    /// Queue a chat for a short name, written by the agent model from the message it began with.
    public void NameLater(string chat, string text)
    {
        if (chat.StartsWith("claude-") || Engine.Account is null || !titled.Add(chat)) return;
        titleQueue.Add((chat, text));
        if (titleJobs.Count == 0) NextTitle();
    }

    /// Name one chat at a time, so a list of old chats does not send a burst of requests.
    void NextTitle()
    {
        if (titleJobs.Count > 0 || titleQueue.Count == 0) return;
        var job = titleQueue[0];
        titleQueue.RemoveAt(0);
        _ = Name();

        async Task Name()
        {
            for (var i = 0; i < 60 && !Engine.Ready; i++) await Task.Delay(1000);
            if (Engine.Account is null || (Engine.Models.FirstOrDefault(m => m.Id == ModelID) ?? Engine.Models.FirstOrDefault(m => m.IsDefault) ?? Engine.Models.FirstOrDefault()) is not { } model) return;
            try
            {
                var titleParams = new JsonObject
                {
                    ["cwd"] = Paths.General, ["ephemeral"] = true, ["approvalPolicy"] = "never", ["model"] = model.Id,
                };
                Engine.ApplySandbox(titleParams, readOnly: true);
                var started = await Engine.Request("thread/start", titleParams);
                if (started.Obj("thread").Str("id") is not { } id) throw new EngineError("No chat was created.");
                titleJobs[id] = job.chat;
                var prompt = "Write a title of two to five words for a chat that begins with the message below. Use plain words "
                    + "in sentence case (a capital only for the first word and for names), with lidar in lowercase, no quotes, no full stop and no coordinates. Reply with the title only and use no tools.\n\nMessage:\n"
                    + (job.text.Length > 600 ? job.text[..600] : job.text);
                var parameters = new JsonObject
                {
                    ["threadId"] = id, ["model"] = model.Id,
                    ["input"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = prompt }),
                };
                if (new[] { "minimal", "low" }.FirstOrDefault(model.Efforts.Contains) is { } low) parameters["effort"] = low;
                await Engine.Request("turn/start", parameters);
            }
            catch (EngineError) { NextTitle(); }
        }
    }

    /// The first line of a model's reply, without quotes or a full stop, at most six words.
    public static string CleanTitle(string reply)
    {
        var line = reply.Split('\n', '\r').FirstOrDefault(l => l.Length > 0) ?? "";
        var bare = line.Trim(' ', '"', '\'', '*', '#', '.', '`', '“', '”', '‘', '’');
        return string.Join(" ", bare.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(6));
    }

    /// A message from the engine: one of Dighouse's own short chats (a title, a second opinion), or the chat's.
    void Notified(string method, JsonObject message)
    {
        var thread = message.Str("threadId");
        if (thread is not null && checkJobs.TryGetValue(thread, out var model))
        {
            if (method == "item/completed" && message.Obj("item") is { } said && said.Str("type") == "agentMessage")
                ModelChecked(model, true, new string((said.Str("text") ?? "").Take(160).ToArray()));
            else if (method == "turn/completed")
            {
                checkJobs.Remove(thread);
                if (message.Obj("turn").Obj("error").Str("message") is { } failure)
                {
                    ModelChecked(model, false, ShortReason(EngineError.Plain(failure)));
                    SecondFailed[model] = failure;
                    Changed(nameof(SecondFailed));
                }
                else if (ModelCheck.GetValueOrDefault(model).text == "Asking…") ModelChecked(model, false, "It finished without a reply.");
                else if (SecondFailed.Remove(model)) Changed(nameof(SecondFailed));
            }
            return;
        }
        if (thread is not null && titleJobs.TryGetValue(thread, out var chat))
        {
            if (method == "item/completed" && message.Obj("item") is { } item && item.Str("type") == "agentMessage") titleReplies[thread] = item.Str("text") ?? "";
            else if (method == "turn/completed")
            {
                titleJobs.Remove(thread);
                titleReplies.Remove(thread, out var reply);
                var name = CleanTitle(reply ?? "");
                _ = Named();

                async Task Named()
                {
                    if (name.Length > 0) await Chat.SetTitle(chat, name);
                    NextTitle();
                }
            }
            return;
        }
        if (method == "turn/completed" && thread is not null && secondLooks.Remove(thread, out var candidate))
        {
            SecondLookBusy = null;
            secondLookModel.Remove(thread, out var used);
            secondLookOf.Remove(thread, out var look);
            if (message.Obj("turn").Obj("error").Str("message") is { } failure)
            {
                if (look is not null && SecondLookFellThrough(look, used, EngineError.Plain(failure))) return;
                SetProblem(candidate, EngineError.Plain(failure));
                SecondLookQueue = [];
                RecordSecondLookFailure(candidate, EngineError.Plain(failure), look?.Path);
            }
            else
            {
                SecondModelRefusal = null;   // it answered, so whatever stopped it before is over
                Store.ReloadIfChanged();
                if (look is not null && !HasSecondLook(look) && SecondLookFellThrough(look, used, "It answered without giving an opinion.")) return;
            }
            Store.ReloadIfChanged();
            // Rebuild the research record of the find's project, once its queued opinions are done when it is not open.
            if ((look?.Path ?? Store.Current?.Path) is { } path && SessionLooks.FirstOrDefault()?.Path != path) _ = UpdateRecord(path);
            NextSecondLook();
            NextSessionLook();
            AfterSecondLooks();
        }
        Chat.Handle(method, message);
        if (method == "turn/completed" && thread?.StartsWith("claude-") == true && Investigating.ContainsKey(thread))
            _ = SearchEnded(thread, message.Obj("turn").Str("status") switch { "completed" => "complete", "interrupted" => "paused", _ => "failed" });
    }

    /// Whether an agent works in the open project, so the map shows the search as it goes.
    async Task WatchRuns()
    {
        while (true)
        {
            var path = Store.Current?.Path;
            // -watchAlways YES shows the live map with no agent running, to rehearse it with tools run by hand.
            var busy = path is not null && (RunningSearch is not null || Chat.Live.Keys.Any(id => Chat.FolderOf(id) == path) || Settings.Shared.Bool("watchAlways"));
            if (Store.Watching != busy) Store.Watching = busy;
            // The store reads the open project's folder every two seconds by itself.
            await Task.Delay(2000);
        }
    }
}
