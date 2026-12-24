using System.Text.Json.Nodes;

namespace Dighouse;

/// Second opinions: a different model looks at each find, asked by Dighouse itself so the agent cannot agree with itself.
public sealed partial class AppState
{
    string? secondModelID = Settings.Shared.String("secondModel"), modelNotice = Settings.Shared.String("modelNotice");
    string? secondLookBusy, reportAfterLooks, opinionsWaiting;
    Dictionary<string, string>? secondModelRefusal = Settings.Shared.Decode<Dictionary<string, string>>("secondModelRefused");
    List<string> secondLookQueue = [];
    int directLeft;

    public string? SecondModelID
    {
        get => secondModelID;
        set
        {
            if (!Set(ref secondModelID, value)) return;
            Settings.Shared.Set("secondModel", value);
            SecondModelRefusal = null;
        }
    }

    /// The second model's provider refused the last request (an account or access problem, not a passing one): the model
    /// and the reason, so Home, the project and Settings can say so instead of offering a step that will fail again.
    public Dictionary<string, string>? SecondModelRefusal
    {
        get => secondModelRefusal;
        set
        {
            if (secondModelRefusal is null && value is null) return;
            secondModelRefusal = value;
            if (value is null) Settings.Shared.Remove("secondModelRefused"); else Settings.Shared.Encode("secondModelRefused", value);
            Changed();
        }
    }

    /// The refusal, when it is for the second model chosen now.
    public string? RefusedSecondModel => SecondModelRefusal is { } r && r.GetValueOrDefault("model") == SecondModelID ? r.GetValueOrDefault("reason") : null;

    /// Said once when a saved model was no longer offered and Dighouse chose another, until the person picks one.
    public string? ModelNotice
    {
        get => modelNotice;
        set { if (Set(ref modelNotice, value)) Settings.Shared.Set("modelNotice", value); }
    }

    /// Second-opinion models that failed during this run of the app, so the next find goes straight to one that works.
    public Dictionary<string, string> SecondFailed { get; } = [];

    /// Every model a second opinion can be asked of: the engine's that read images, and Claude through Claude Code.
    public List<ModelInfo> OpinionChoices
    {
        get
        {
            List<ModelInfo> list = [];
            if (Keys.Read("anthropic_api_key").Length > 0)
                list.AddRange([ModelInfo.Vision("anthropic/claude-sonnet-5-5", "Claude Sonnet 5.5 (Anthropic API)"), ModelInfo.Vision("anthropic/claude-haiku-5-5", "Claude Haiku 5.5 (Anthropic API)")]);
            if (Keys.Read("openai_api_key").Length > 0)
                list.AddRange([ModelInfo.Vision("openai/gpt-6-luna", "GPT-6 Luna (OpenAI API)"), ModelInfo.Vision("openai/gpt-5.4-mini", "GPT-5.4 mini (OpenAI API)")]);
            if (Keys.LocalUrl(Keys.Read("local_base_url")) is not null && Keys.Read("local_model") is { Length: > 0 } local)
                list.Add(ModelInfo.Vision("local/" + local, local + " (Local server)"));
            if (Engine.Account is not null) list.AddRange(Engine.Models.Where(m => m.ReadsImages));
            return list;
        }
    }

    /// The models a second opinion is asked of, in order: the person's choice, then Dighouse's order, keeping only
    /// models on offer that read images and have not failed this run.
    public List<string> SecondOpinionModels
    {
        get
        {
            var offered = OpinionChoices.Select(m => m.Id).ToHashSet();
            var chosen = new[] { SecondModelID }.OfType<string>().Concat(ModelInfo.SecondOpinionOrder)
                .Where(id => offered.Contains(id) && !SecondFailed.ContainsKey(id)).Distinct().ToList();
            if (chosen.Count > 0) return chosen;
            // With only a ChatGPT sign-in (no direct API), every model comes from one maker: ask a different one than the
            // agent's, and say on the record that it is from the same maker.
            return OpinionChoices.Where(m => m.ReadsImages && m.Id != (ModelID ?? Engine.DefaultModel) && !SecondFailed.ContainsKey(m.Id)).Select(m => m.Id).Take(2).ToList();
        }
    }

    /// A second model's name as the record keeps it: from the same maker as the agent's, when no other maker is on offer.
    public string SecondOpinionLabel(string id)
    {
        var name = OpinionChoices.FirstOrDefault(m => m.Id == id)?.Name ?? id;
        return ModelInfo.Maker(id) == ModelInfo.Maker(ModelID ?? Engine.DefaultModel ?? "") ? name + " (same maker as the agent)" : name;
    }

    public string SecondModelName => OpinionChoices.FirstOrDefault(m => m.Id == SecondModelID)?.Name ?? "Choose a model";

    /// After the model list loads: a saved model that is no longer offered (Google's, for one) is replaced.
    public void ReconcileModels()
    {
        ModelNotice = null;
        var offered = Models.Select(m => m.Id).ToHashSet();
        if (!Starting && ModelID is { } id && !offered.Contains(id)) ModelID = Models.FirstOrDefault()?.Id;
        if (!OpinionChoices.Any(m => m.Id == SecondModelID))
            SecondModelID = ModelInfo.SecondOpinionOrder.FirstOrDefault(id => OpinionChoices.Any(m => m.Id == id)) ?? OpinionChoices.FirstOrDefault()?.Id;
        if (!Starting) RecentModels = RecentModels.Where(offered.Contains).ToList();
        Changed(nameof(Models));
        Changed(nameof(ModelReady));
    }

    /// One find to ask a second opinion about, in any project folder.
    public sealed record SecondLookItem(string Path, string Id, string Tile, double X, double Y);

    readonly Dictionary<string, string> secondLooks = [], secondLookModel = [];
    readonly Dictionary<string, SecondLookItem> secondLookOf = [];

    /// Finds in the open project still to be asked about, and the one being asked about now.
    public List<string> SecondLookQueue { get => secondLookQueue; private set { secondLookQueue = value; Changed(); } }
    public string? SecondLookBusy { get => secondLookBusy; private set => Set(ref secondLookBusy, value); }
    /// What went wrong with the last second opinion asked for, by find.
    public Dictionary<string, string> SecondLookProblem { get; } = [];
    /// The project whose report waits for its second opinions.
    public string? ReportAfterLooks { get => reportAfterLooks; private set => Set(ref reportAfterLooks, value); }
    /// Finds in the batch being asked straight of the model.
    public int DirectLeft { get => directLeft; private set => Set(ref directLeft, value); }
    /// Finds waiting for a second opinion in projects that are not open, such as those a timed session made.
    public List<SecondLookItem> SessionLooks { get; private set; } = [];

    void SetProblem(string candidate, string? problem)
    {
        if (problem is null) SecondLookProblem.Remove(candidate); else SecondLookProblem[candidate] = problem;
        Changed(nameof(SecondLookProblem));
    }

    /// The usage left below which second opinions billed to this account wait.
    public const int OpinionFloor = 20;

    /// Why second opinions are waiting, when the account they are billed to is nearly used up.
    public string? OpinionsWaiting { get => opinionsWaiting; private set => Set(ref opinionsWaiting, value); }
    bool opinionsRecheck;

    /// True for models billed to the active Codex account.
    public static bool OnThisAccount(string model) => !model.Contains('/');

    /// False, and second opinions wait, while the account they use has less than the floor left. Checked again every five
    /// minutes; they carry on by themselves once there is room.
    bool RoomForOpinions()
    {
        if (SecondOpinionModels.FirstOrDefault() is not { } model || !OnThisAccount(model) || Chat.UsageLeft is not { } left || left >= OpinionFloor)
        {
            OpinionsWaiting = null;
            return true;
        }
        OpinionsWaiting = $"Second opinions wait: {left}% of the account's usage is left. They carry on when it resets.";
        if (!opinionsRecheck)
        {
            opinionsRecheck = true;
            _ = Again();
        }
        return false;

        async Task Again()
        {
            await Task.Delay(TimeSpan.FromMinutes(5));
            opinionsRecheck = false;
            if ((await Engine.Try("account/rateLimits/read")).Obj("rateLimits") is { } limits) Chat.UsageLeft = ChatModel.Left(limits);
            NextSecondLook();
            NextSessionLook();
        }
    }

    void NextSecondLook()
    {
        if ((!DirectOpinions && !Engine.IsApiKey) || SecondLookBusy is not null || SecondLookQueue.Count == 0 || !RoomForOpinions()) return;
        if (DirectOpinions && Store.Current?.Path is { } path)
        {
            var ids = SecondLookQueue.Take(40).ToList();
            SecondLookQueue = SecondLookQueue.Skip(ids.Count).ToList();
            AskDirect(ids.Select(id => Store.Candidate(id)).OfType<Candidate>().Select(c => new SecondLookItem(path, c.Id, c.Tile, c.X, c.Y)).ToList());
            return;
        }
        var first = SecondLookQueue[0];
        SecondLookQueue = SecondLookQueue.Skip(1).ToList();
        if (Store.Candidate(first) is { } candidate) SecondLook(candidate);
    }

    /// A second opinion that could not be had goes on the project's record, so the report says it was asked for.
    void RecordSecondLookFailure(string candidate, string reason, string? folder = null)
    {
        // A refusal by the provider will happen again on the next find, so remember it until the person chooses another model.
        var lower = reason.ToLowerInvariant();
        if (SecondModelID is { } id && new[] { "403", "401", "permission", "disabled", "forbidden", "not found", "unauthorized", "access denied" }.Any(lower.Contains))
            SecondModelRefusal = new() { ["model"] = id, ["reason"] = reason.Length > 300 ? reason[..300] : reason };
        if ((folder ?? Store.Current?.Path) is not { } path) return;
        var model = SecondModelName;
        _ = Record();

        async Task Record()
        {
            try { await Engine.CallTool("second_look_failed", new JsonObject { ["project"] = path, ["candidate"] = candidate, ["model"] = model, ["reason"] = reason }); }
            catch (EngineError) { }
            Store.ReloadIfChanged();
        }
    }

    /// When a second-opinion model fails, set it aside for this run and ask the next one about the same find. Returns
    /// false when no model is left, so the failure is recorded as before.
    bool SecondLookFellThrough(SecondLookItem look, string? model, string reason)
    {
        if (model is null) return false;
        SecondFailed[model] = reason;
        Changed(nameof(SecondFailed));
        if (SecondOpinionModels.Count == 0) return false;
        AskLook(look);
        return true;
    }

    /// Whether a find's record already holds a second opinion, read from its file.
    public static bool HasSecondLook(SecondLookItem look)
    {
        try { return File.ReadAllText(Path.Combine(look.Path, "candidates", look.Id + ".md")).Contains("\"second_look\": {"); }
        catch (IOException) { return false; }
    }

    public void SecondLook(Candidate c)
    {
        if (Store.Current is not { } project) return;
        var look = new SecondLookItem(project.Path, c.Id, c.Tile, c.X, c.Y);
        if (DirectOpinions) AskDirect([look]); else AskLook(look);
    }

    /// Use the paid API or local server selected for bulk opinions.
    bool DirectOpinions => !Settings.Shared.Bool("chatOpinions") && SecondOpinionModels.FirstOrDefault() is { } first && AskedDirectly(first);

    bool AskedDirectly(string id) => ModelInfo.Direct(id);

    /// Ask for second opinions on finds in one project folder, a few at a time, through the tools. A model that fails is
    /// set aside for this run, as in the chat path; each record names the model that answered.
    void AskDirect(List<SecondLookItem> looks)
    {
        if (looks.FirstOrDefault()?.Path is not { } path || SecondLookBusy is not null) return;
        var models = string.Join("|", SecondOpinionModels.Where(AskedDirectly).Select(id => id + "=" + SecondOpinionLabel(id)));
        SecondLookBusy = looks[0].Id;
        DirectLeft = looks.Count;
        foreach (var look in looks) SetProblem(look.Id, null);
        _ = Ask();

        async Task Ask()
        {
            try
            {
                var reply = await Engine.CallTool("ask_second_opinions", new JsonObject { ["project"] = path, ["candidates"] = string.Join(",", looks.Select(l => l.Id)), ["models"] = models });
                if (Json.ParseObject(reply) is { } info)
                {
                    foreach (var (model, reason) in info.Obj("models_set_aside") ?? []) SecondFailed[model] = reason.Str() ?? "";
                    foreach (var row in info.Objs("failed")) if (row.Str("candidate") is { } id) SetProblem(id, row.Str("failed"));
                    if (info.Objs("answered").Any()) SecondModelRefusal = null;
                }
            }
            catch (EngineError error)
            {
                foreach (var look in looks) SetProblem(look.Id, error.Message);
            }
            SecondLookBusy = null;
            DirectLeft = 0;
            Store.ReloadIfChanged();
            // The record and the newest report follow the opinions straight away.
            if (SessionLooks.FirstOrDefault()?.Path != path || Store.Current?.Path == path) await UpdateRecord(path);
            NextSecondLook();
            NextSessionLook();
            AfterSecondLooks();
        }
    }

    /// Ask a different model for an independent opinion on a candidate, in its own short conversation.
    void AskLook(SecondLookItem look)
    {
        // Claude Code's models are asked only straight, through the tools; an agent chat runs on the engine's own models.
        if (SecondOpinionModels.FirstOrDefault(m => !ModelInfo.Unsupported(m)) is not { } model || SecondLookBusy is not null) return;
        var modelName = SecondOpinionLabel(model);
        SecondLookBusy = look.Id;
        SetProblem(look.Id, null);
        var prompt = "You are giving an independent second opinion on a possible archaeological feature. Do not read the candidate's "
            + "record, the notes, or any other file. The two pictures show its tile, north up, in composite and local relief; the "
            + "feature is inside the orange ring. Judge only what is inside the ring: first say in a few words what is there, then "
            + $"decide whether it looks built by people. Then call second_look with project {look.Path}, candidate {look.Id}, "
            + $"your verdict as agrees, model \"{modelName}\", and a one-sentence note. Do nothing else.";
        _ = Ask();

        async Task Ask()
        {
            try
            {
                var lookParams = new JsonObject
                {
                    ["cwd"] = look.Path, ["ephemeral"] = true, ["approvalPolicy"] = "never", ["model"] = model,
                };
                Engine.ApplySandbox(lookParams, readOnly: true);
                var started = await Engine.Request("thread/start", lookParams);
                if (started.Obj("thread").Str("id") is not { } id) throw new EngineError("No chat was created.");
                secondLooks[id] = look.Id;
                secondLookModel[id] = model;
                secondLookOf[id] = look;
                // The same pictures the direct API path sends, the find ringed, made by the tools and handed over as images.
                var made = await Engine.CallTool("opinion_pictures", new JsonObject { ["project"] = look.Path, ["candidate"] = look.Id });
                var input = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = prompt });
                foreach (var picture in Json.ParseObject(made).Strs("pictures")) input.Add(new JsonObject { ["type"] = "localImage", ["path"] = picture });
                await Engine.Request("turn/start", new JsonObject { ["threadId"] = id, ["model"] = model, ["input"] = input });
            }
            catch (EngineError error)
            {
                SecondLookBusy = null;
                if (SecondLookFellThrough(look, model, error.Message)) return;
                SecondLookQueue = [];
                SetProblem(look.Id, error.Message);
                RecordSecondLookFailure(look.Id, error.Message, look.Path);
                AfterSecondLooks();
            }
        }
    }

    /// Work a person may leave running: an agent's turn or goal, or second opinions.
    public bool Working => Chat.Live.Count > 0 || Chat.Goals.Count > 0 || SecondOpinionsLeft > 0;

    /// Second opinions still to come, in the open project and in projects a timed session touched.
    public int SecondOpinionsLeft => SecondLookQueue.Count + SessionLooks.Count + (SecondLookBusy is null ? 0 : Math.Max(DirectLeft, 1));

    void NextSessionLook()
    {
        if ((!DirectOpinions && !Engine.IsApiKey) || SecondLookBusy is not null || SecondLookQueue.Count > 0 || SessionLooks.Count == 0 || !RoomForOpinions()) return;
        if (DirectOpinions)
        {
            var path = SessionLooks[0].Path;
            var batch = SessionLooks.TakeWhile(l => l.Path == path).Take(40).ToList();
            SessionLooks = SessionLooks.Skip(batch.Count).ToList();
            Changed(nameof(SessionLooks));
            AskDirect(batch);
            return;
        }
        var next = SessionLooks[0];
        SessionLooks = SessionLooks.Skip(1).ToList();
        Changed(nameof(SessionLooks));
        AskLook(next);
    }

    /// Queue a second opinion for every open find without one in these project folders, and start.
    /// The folders are read in the background: a sweep's 8,065 finds took 1.4 s to read, which froze the window.
    public void AskSecondOpinions(IReadOnlyList<string> folders)
    {
        if (!DirectOpinions && !Engine.IsApiKey) return;
        _ = Queue();

        async Task Queue()
        {
            var found = await Task.Run(() => folders.Select(folder =>
            {
                var all = ProjectStore.ReadCandidates(folder, ProjectStore.Look(folder).records);
                return (folder, all, ids: ProjectStore.WorthAsking(all));
            }).ToList());
            var queued = SessionLooks.Select(l => l.Path + "/" + l.Id).ToHashSet();
            foreach (var (folder, all, ids) in found)
            {
                foreach (var id in ids)
                {
                    if (!queued.Add(folder + "/" + id) || all.FirstOrDefault(c => c.Id == id) is not { Tile.Length: > 0 } c) continue;
                    SessionLooks.Add(new SecondLookItem(folder, id, c.Tile, c.X, c.Y));
                }
            }
            Changed(nameof(SessionLooks));
            NextSessionLook();
        }
    }
}
