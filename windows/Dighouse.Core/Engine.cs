using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Dighouse;

public sealed class EngineError(string message) : Exception(message)
{
    /// Providers often wrap their message in JSON; show the sentence inside.
    public static string Plain(string raw)
    {
        var outer = Json.ParseObject(raw);
        return outer is null ? raw : outer.Obj("error").Str("message") ?? outer.Str("message") ?? raw;
    }
}

/// Splits the engine's output into messages on a background thread, so a large reply never stalls the window.
public sealed class LineParser
{
    readonly MemoryStream buffer = new();

    public List<JsonObject> Feed(ReadOnlySpan<byte> data)
    {
        var found = new List<JsonObject>();
        var rest = data;
        // Only the new bytes are searched for a line end, so a reply of many megabytes is read once.
        while (rest.IndexOf((byte)0x0A) is var newline and >= 0)
        {
            buffer.Write(rest[..newline]);
            if (Json.ParseObject(Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length)) is { } message) found.Add((JsonObject)Scrub(message)!);
            buffer.SetLength(0);
            rest = rest[(newline + 1)..];
        }
        buffer.Write(rest);
        return found;
    }

    /// Tool results carry images as long base64 strings. The app shows the files instead, so drop them here.
    static JsonNode? Scrub(JsonNode? value)
    {
        if (value is JsonObject dict)
        {
            foreach (var key in dict.Select(p => p.Key).ToList())
            {
                if (key == "data" && dict[key].Str() is { Length: > 4096 }) dict[key] = "";
                else Scrub(dict[key]);
            }
        }
        else if (value is JsonArray list)
        {
            foreach (var inner in list) Scrub(inner);
        }
        return value;
    }
}

public sealed record Connection(string Name, int Tools)
{
    public string Id => Name;
}

/// The Codex engine, run as a child process and spoken to in JSON lines.
public sealed class Engine : Observable
{
    bool ready;
    string? problem, account, plan, defaultModel;
    IReadOnlyList<ModelInfo> models = [];
    IReadOnlyList<Connection> connections = [];
    IReadOnlyList<string> plugins = [];
    int toolCount;
    bool connectionsRead;

    public bool Ready { get => ready; private set => Set(ref ready, value); }
    public string? Problem { get => problem; private set => Set(ref problem, value); }
    public string? Account { get => account; private set => Set(ref account, value); }
    public string? Plan { get => plan; private set => Set(ref plan, value); }
    public IReadOnlyList<ModelInfo> Models { get => models; private set => Set(ref models, value); }
    public string? DefaultModel { get => defaultModel; private set => Set(ref defaultModel, value); }
    public IReadOnlyList<Connection> Connections { get => connections; private set => Set(ref connections, value); }
    public IReadOnlyList<string> Plugins { get => plugins; private set => Set(ref plugins, value); }
    public int ToolCount { get => toolCount; private set => Set(ref toolCount, value); }
    /// True once the engine has said what else is connected, so a page can tell "none" from "not read yet".
    public bool ConnectionsRead { get => connectionsRead; private set => Set(ref connectionsRead, value); }

    public Action<string, JsonObject>? OnNotification;
    public Action<JsonNode, string, JsonObject>? OnServerRequest;

    /// Opens a web page in the person's browser. Tests put their own in its place.
    public static Action<string> OpenPage = url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    /// The app's version, sent to the engine when it starts.
    public static string Version = "0.2.1";

    Process? process;
    /// Whether the engine process is up, so it can be asked to sign in before its models are listed.
    public bool Running => process is { HasExited: false };
    Stream? input;
    readonly object writing = new();
    int nextID;
    readonly ConcurrentDictionary<int, TaskCompletionSource<JsonObject>> waiting = new();
    string? serviceThread;
    bool connectionsLoaded;

    /// The arguments the engine is started with. The same as on the Mac (Engine.swift), with three additions for Windows:
    /// the sandbox setting without which the engine turns workspace-write into read-only there, the cache and keys
    /// folders, and UTF-8 for the tool server's own output.
    public static List<string> Arguments(string toolsBinary, IEnumerable<ToolServer> extraServers, string? claude = null)
    {
        var folders = new List<string>
        {
            $"DIGHOUSE_PROJECTS_HOME={Toml(Paths.ProjectsHome)}", $"DIGHOUSE_GITHUB_HOME={Toml(Paths.GithubHome)}",
            $"DIGHOUSE_CACHE={Toml(Paths.Cache)}", $"DIGHOUSE_KEYS={Toml(Paths.Keys)}", "PYTHONUTF8=\"1\"",
        };
        // Claude Code's place too, when there is one, so second opinions can be asked of Claude through it.
        if (claude is not null) folders.Add($"DIGHOUSE_CLAUDE={Toml(claude)}");
        var arguments = new List<string>
        {
            "app-server",
            // Codex's memories hold notes from the person's other chats. A search works from the project's own record,
            // and a blind test must not learn the site's name from a note, so Dighouse's engine runs without them.
            "-c", "features.memories=false",
            "-c", $"mcp_servers.dighouse.command={Toml(toolsBinary)}",
            "-c", "mcp_servers.dighouse.args=[]",
            "-c", "mcp_servers.dighouse.startup_timeout_sec=60",
            // Downloading a survey's tiles for a few square km can take well over the default five minutes.
            "-c", "mcp_servers.dighouse.tool_timeout_sec=1200",
            // Newer engines ask before every tool call. Dighouse's own tools are part of the app, so they are approved here;
            // tools the person adds still ask.
            "-c", "mcp_servers.dighouse.default_tools_approval_mode=\"approve\"",
            // The engine starts tool servers with only a few of its own variables, so the folders go in the server's own
            // settings: where init_project puts a project named without a folder, and the GitHub folder, used only when
            // the person asks to work out of it.
            "-c", "mcp_servers.dighouse.env={" + string.Join(",", folders) + "}",
            // "unelevated" keeps the model's commands inside the chat's folder without asking for an administrator.
            "-c", "windows.sandbox=\"unelevated\"",
        };
        foreach (var server in extraServers)
        {
            var parts = Words(server.Command);
            if (parts.Count == 0 || server.Key.Length == 0) continue;
            arguments.AddRange(["-c", $"mcp_servers.{server.Key}.command={Toml(parts[0])}",
                                "-c", $"mcp_servers.{server.Key}.args=[{string.Join(",", parts.Skip(1).Select(Toml))}]"]);
        }
        return arguments;
    }

    /// Start the engine. codex is the program, or a whole command when a test runs a stand-in ("python" "fake_engine.py").
    public async Task Start(string codex, string toolsBinary, string path, IEnumerable<ToolServer> extraServers, string? claude = null)
    {
        Stop();
        Problem = null;
        connectionsLoaded = false;
        ConnectionsRead = false;
        var command = File.Exists(codex) ? [codex] : Words(codex);
        var env = Shell.CleanEnvironment();
        env["PATH"] = path;
        // The engine keeps its chats in Dighouse's own folder, so they do not appear in the Codex app.
        Paths.PrepareCodexHome();
        env["CODEX_HOME"] = Paths.CodexHome;
        var start = Shell.Quiet(command[0], command.Skip(1).Concat(Arguments(toolsBinary, extraServers, claude)), env);
        start.RedirectStandardInput = true;
        start.StandardInputEncoding = new UTF8Encoding(false);
        Process p;
        try { p = Process.Start(start) ?? throw new InvalidOperationException("no process"); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Problem = $"Could not start the Codex engine: {e.Message}";
            return;
        }
        process = p;
        input = p.StandardInput.BaseStream;
        p.ErrorDataReceived += (_, _) => { };   // what the engine says about itself is not shown
        p.BeginErrorReadLine();
        _ = Task.Run(() => Read(p));
        try
        {
            // The experimental API is needed to read chats the engine stores page by page.
            await Request("initialize", new JsonObject
            {
                ["clientInfo"] = new JsonObject { ["name"] = "dighouse", ["title"] = "Dighouse", ["version"] = Version },
                ["capabilities"] = new JsonObject { ["experimentalApi"] = true },
            });
            Send(new JsonObject { ["method"] = "initialized" });
            var who = await Request("account/read");
            if (who.Obj("account") is { } acct)
            {
                Account = Who(acct);
                Plan = acct.Str("planType");
            }
            await LoadModels();
            var service = await Request("thread/start", new JsonObject { ["cwd"] = Paths.Support, ["ephemeral"] = true, ["approvalPolicy"] = "never" });
            serviceThread = service.Obj("thread").Str("id");
            DefaultModel = service.Str("model");
            Ready = true;
        }
        catch (EngineError e)
        {
            Problem = $"The Codex engine did not answer: {e.Message}";
        }
    }

    public void Stop()
    {
        var p = process;
        process = null;
        input = null;
        Ready = false;
        serviceThread = null;
        if (p is null) return;
        try { if (!p.HasExited) p.Kill(entireProcessTree: true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    void Read(Process p)
    {
        var parser = new LineParser();
        var bytes = new byte[1 << 16];
        var output = p.StandardOutput.BaseStream;
        try
        {
            int n;
            while ((n = output.Read(bytes, 0, bytes.Length)) > 0)
            {
                var messages = parser.Feed(bytes.AsSpan(0, n));
                if (messages.Count > 0) OnHome(() => messages.ForEach(Dispatch));
            }
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        OnHome(() => { if (process == p) Ended(); });
    }

    void Ended()
    {
        Ready = false;
        Problem = "The Codex engine stopped.";
        foreach (var id in waiting.Keys)
        {
            if (waiting.TryRemove(id, out var waiter)) waiter.TrySetException(new EngineError("The Codex engine stopped."));
        }
    }

    async Task LoadModels()
    {
        var found = new List<ModelInfo>();
        string? cursor = null;
        do
        {
            var query = new JsonObject { ["limit"] = 100 };
            if (cursor is not null) query["cursor"] = cursor;
            var page = await Request("model/list", query);
            foreach (var m in page.Objs("data"))
            {
                var id = m.Str("id") ?? "";
                if (m.Bool("hidden") == true || ModelInfo.Unsupported(id)) continue;
                var inputs = m.Strs("inputModalities");
                var steps = m.Objs("supportedReasoningEfforts").ToList();
                var notes = new Dictionary<string, string>();
                foreach (var step in steps)
                {
                    if (step.Str("reasoningEffort") is { } effort && step.Str("description") is { } note) notes.TryAdd(effort, note);
                }
                found.Add(new ModelInfo(id, m.Str("displayName") ?? id, inputs.Contains("image"), inputs.Contains("audio"), m.Bool("isDefault") ?? false,
                                        steps.Select(s => s.Str("reasoningEffort")).OfType<string>().ToList(), m.Str("defaultReasoningEffort")) { EffortNotes = notes });
            }
            cursor = page.Str("nextCursor");
        } while (cursor is not null);
        Models = found;
    }

    /// What the person's Codex setup adds: other tool servers and enabled plugins.
    /// Asked once per engine start, since listing every server's tools takes the engine a few seconds.
    public async Task LoadConnections()
    {
        if (!Ready || connectionsLoaded) return;
        connectionsLoaded = true;
        if (await Try("mcpServerStatus/list") is { } listed)
        {
            var servers = listed.Objs("data").ToList();
            ToolCount = servers.FirstOrDefault(s => s.Str("name") == "dighouse").Obj("tools")?.Count ?? 0;
            Connections = servers.Where(s => s.Str("name") is { } name && name != "dighouse")
                .Select(s => new Connection(s.Str("name")!, s.Obj("tools")?.Count ?? 0)).OrderByDescending(c => c.Tools).ToList();
        }
        if (await Try("plugin/installed") is { } installed)
        {
            Plugins = installed.Objs("marketplaces").SelectMany(m => m.Objs("plugins"))
                .Where(p => p.Bool("installed") == true && p.Bool("enabled") == true)
                .Select(p => p.Str("name")).OfType<string>().Order(StringComparer.Ordinal).ToList();
        }
        ConnectionsRead = true;
    }

    // MARK: talking to the engine

    /// Sign the engine in with ChatGPT from the app: it hands out a sign-in page, the person signs in in their browser,
    /// and the account shows here once the engine has it. Dighouse never sees the password.
    public async Task SignIn()
    {
        var reply = await Request("account/login/start", new JsonObject { ["type"] = "chatgpt" });
        if (reply.Str("authUrl") is not { } link || !Uri.TryCreate(link, UriKind.Absolute, out _)) throw new EngineError("The engine gave no sign-in page.");
        OpenPage(link);
        for (var i = 0; i < 300; i++)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            if ((await Try("account/read")).Obj("account") is { } acct)
            {
                Account = Who(acct);
                return;
            }
        }
        throw new EngineError("Sign-in did not finish within five minutes. Press Sign in to try again.");
    }

    /// Sign the engine in with an OpenAI API key, for a person without a ChatGPT plan. Each request is billed to the key.
    public async Task SignIn(string apiKey, HttpMessageHandler? web = null)
    {
        var key = apiKey.Trim();
        // The engine takes any text as a key, so ask OpenAI first: a mistyped key should fail here, not at the first search.
        int status;
        try
        {
            using var client = web is null ? new HttpClient() : new HttpClient(web, false);
            client.Timeout = TimeSpan.FromSeconds(15);
            using var check = new HttpRequestMessage(HttpMethod.Get, "https://api.openai.com/v1/models");
            check.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
            status = (int)(await client.SendAsync(check)).StatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new EngineError($"Could not reach OpenAI to check the key: {e.Message}");
        }
        if (status != 200) throw new EngineError(status == 401 ? "OpenAI did not accept the key. Check it and paste it again." : $"OpenAI answered {status} when the key was checked.");
        await Request("account/login/start", new JsonObject { ["type"] = "apiKey", ["apiKey"] = key });
        if ((await Request("account/read")).Obj("account") is not { } acct) throw new EngineError("The engine did not take the key.");
        Account = Who(acct);
        Plan = null;
    }

    /// The account in words: an email for a ChatGPT sign-in, or what kind of key it is.
    public static string Who(JsonObject acct)
    {
        if (acct.Str("email") is { Length: > 0 } email) return email;
        return acct.Str("type") switch
        {
            "apiKey" => "an OpenAI API key",
            "amazonBedrock" => "Amazon Bedrock",
            { } other => other,
            null => "an account",
        };
    }

    public Task<JsonObject> Request(string method, JsonObject? parameters = null)
    {
        if (input is null) return Task.FromException<JsonObject>(new EngineError("The Codex engine is not running."));
        var id = Interlocked.Increment(ref nextID);
        var waiter = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        waiting[id] = waiter;
        Send(new JsonObject { ["id"] = id, ["method"] = method, ["params"] = parameters ?? [] });
        return waiter.Task;
    }

    /// A request whose failure does not matter: null in place of an error (Swift's try?).
    public async Task<JsonObject?> Try(string method, JsonObject? parameters = null)
    {
        try { return await Request(method, parameters); } catch (EngineError) { return null; }
    }

    public void Respond(JsonNode id, JsonObject result) => Send(new JsonObject { ["id"] = id.DeepClone(), ["result"] = result });

    public void Refuse(JsonNode id, string why) => Send(new JsonObject { ["id"] = id.DeepClone(), ["error"] = new JsonObject { ["code"] = -32601, ["message"] = why } });

    /// Call one Dighouse tool directly, without an agent, and return its text.
    public async Task<string> CallTool(string tool, JsonObject arguments)
    {
        var reply = await Request("mcpServer/tool/call", new JsonObject
        {
            ["threadId"] = serviceThread ?? "", ["server"] = "dighouse", ["tool"] = tool, ["arguments"] = arguments,
        });
        var texts = reply.Objs("content").Select(c => c.Str("text")).OfType<string>().ToList();
        if (reply.Bool("isError") == true) throw new EngineError(string.Join("\n", texts));
        // A tool that returns a list sends one block per entry; put them back together as one JSON list.
        return texts.Count > 1 ? "[" + string.Join(",", texts) + "]" : texts.FirstOrDefault() ?? "";
    }

    /// The entries of a tool reply that is a list, or a single entry.
    public static List<JsonObject> Rows(string text) => Json.Parse(text) switch
    {
        JsonArray list => list.OfType<JsonObject>().ToList(),
        JsonObject one => [one],
        _ => [],
    };

    void Send(JsonObject message)
    {
        var stream = input;
        if (stream is null) return;
        var data = Encoding.UTF8.GetBytes(message.ToJsonString() + "\n");
        try
        {
            lock (writing)
            {
                stream.Write(data);
                stream.Flush();
            }
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }

    void Dispatch(JsonObject message)
    {
        var method = message.Str("method");
        var id = message.At("id");
        if (method is not null && id is not null)
        {
            OnServerRequest?.Invoke(id, method, message.Obj("params") ?? []);
        }
        else if (method is not null)
        {
            OnNotification?.Invoke(method, message.Obj("params") ?? []);
        }
        else if (id.Int() is { } number && waiting.TryRemove(number, out var waiter))
        {
            if (message.Obj("error") is { } error) waiter.TrySetException(new EngineError(error.Str("message") ?? "The engine reported an error."));
            else waiter.TrySetResult(message.Obj("result") ?? []);
        }
    }

    public static string Toml(string s) => Paths.Toml(s);

    /// Split a command into words, keeping anything inside double quotes together so paths may hold spaces.
    public static List<string> Words(string command)
    {
        var found = new List<string>();
        var word = new StringBuilder();
        var quoted = false;
        foreach (var c in command)
        {
            if (c == '"') quoted = !quoted;
            else if (c == ' ' && !quoted)
            {
                if (word.Length > 0) { found.Add(word.ToString()); word.Clear(); }
            }
            else word.Append(c);
        }
        if (word.Length > 0) found.Add(word.ToString());
        return found;
    }
}
