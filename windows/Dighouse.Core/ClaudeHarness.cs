using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Dighouse;

/// Interactive chats use the official Claude Code CLI and its own sign-in.
public sealed class ClaudeHarness : Observable
{
    public string? Binary { get; set; }
    public string PathEnv { get; set; } = "";
    public string ToolsBinary { get; set; } = "";
    public bool Ready { get; private set; }
    public string? Account { get; private set; }
    public string? Plan { get; private set; }
    public int? UsageLeft { get; private set; }
    public bool SigningIn => login is not null;
    public string? SignInUrl { get; private set; }
    public string? UsageWindow { get; private set; }
    public Action<string, JsonObject>? Notify;
    Process? login;
    bool cancelledLogin;
    readonly Dictionary<string, CancellationTokenSource> running = [];
    static string DirectoryPath => Path.Combine(Paths.Support, "Claude");
    static string Store => Path.Combine(DirectoryPath, "threads.json");
    public sealed record Message(string Role, string Text, string Turn, List<string> Images);
    public sealed class Thread
    {
        public string Id { get; set; } = "claude-" + Guid.NewGuid();
        public string Folder { get; set; } = "";
        public string Title { get; set; } = "New chat";
        public string Model { get; set; } = "claude/sonnet";
        public string? Session { get; set; }
        public bool Archived { get; set; }
        public List<Message> Messages { get; set; } = [];
        public ChatThread Row => new(Id, Title, true);
        public List<ChatItem> Items() => Messages.Select(m => new ChatItem { Id = Guid.NewGuid().ToString(),
            Turn = m.Turn, Kind = m.Role == "user" ? ChatItem.Kinds.User : ChatItem.Kinds.Agent, Text = m.Text, Images = m.Images }).ToList();
    }

    List<Thread>? threads;
    bool unreadableIndex;
    public List<Thread> Threads => threads ??= LoadThreads();
    List<Thread> LoadThreads()
    {
        if (!File.Exists(Store)) return [];
        try { return JsonSerializer.Deserialize<List<Thread>>(File.ReadAllText(Store)) ?? []; }
        catch (JsonException) { unreadableIndex = true; return []; }
    }
    public Thread? Find(string? id) => id?.StartsWith("claude-") == true ? Threads.FirstOrDefault(t => t.Id == id) : null;
    public void Save()
    {
        Directory.CreateDirectory(DirectoryPath);
        var temp = Store + "." + Guid.NewGuid() + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(Threads));
        if (unreadableIndex)
        {
            File.Replace(temp, Store, Store + "." + Guid.NewGuid() + ".bak");
            unreadableIndex = false;
        }
        else File.Move(temp, Store, true);
    }
    public Thread Create(string folder, string title, string model)
    {
        var t = new Thread { Folder = folder, Title = title, Model = model };
        Threads.Insert(0, t);
        Save();
        return t;
    }

    ProcessStartInfo Command(IEnumerable<string> args, string? folder = null)
    {
        var start = ClaudeCode.Command(Binary ?? throw new EngineError("Install Claude Code first."), args, PathEnv, folder);
        start.RedirectStandardInput = true;
        start.StandardInputEncoding = new UTF8Encoding(false);
        return start;
    }

    public async Task Refresh()
    {
        JsonObject? auth = null;
        if (Binary is not null)
        {
            try
            {
                using var child = Process.Start(Command(["auth", "status", "--json"]))!;
                var error = child.StandardError.ReadToEndAsync();
                var read = child.StandardOutput.ReadToEndAsync();
                try { await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15)); }
                catch (TimeoutException) { if (!child.HasExited) child.Kill(true); }
                await error;
                var output = await read;
                var first = output.IndexOf('{');
                var last = output.LastIndexOf('}');
                if (first >= 0 && last >= first) auth = Json.ParseObject(output[first..(last + 1)]);
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or EngineError) { }
        }
        Ready = auth.Bool("loggedIn") == true;
        Account = Ready ? auth.Str("email") ?? (auth.Str("authMethod") is "console" or "api_key" ? "Anthropic Console" : "Claude account") : null;
        Plan = auth.Str("subscriptionType") ?? auth.Str("plan");
        Changed(nameof(Ready));
    }

    public async Task SignIn()
    {
        if (SigningIn) return;
        Process StartLogin()
        {
            try { return Process.Start(Command(["auth", "login", "--claudeai"]))!; }
            catch (System.ComponentModel.Win32Exception e) { throw new EngineError("Could not start Claude Code sign-in: " + e.Message); }
        }
        using var child = StartLogin();
        login = child;
        cancelledLogin = false;
        SignInUrl = null;
        Changed(nameof(SigningIn));
        async Task Capture(StreamReader reader)
        {
            var buffer = new char[1024];
            var tail = "";
            int count;
            while ((count = await reader.ReadAsync(buffer)) > 0)
            {
                tail += new string(buffer, 0, count);
                var url = Regex.Match(tail, """https://[^\s"'<>\x00-\x1f]+""").Value.TrimEnd('.', ',', ')');
                if (Uri.TryCreate(url, UriKind.Absolute, out _) && SignInUrl != url)
                {
                    SignInUrl = url;
                    Changed(nameof(SignInUrl));
                }
                if (tail.Length > 8192) tail = tail[^4096..];
            }
        }
        try
        {
            var reads = Task.WhenAll(Capture(child.StandardOutput), Capture(child.StandardError));
            var exit = child.WaitForExitAsync();
            var deadline = Stopwatch.StartNew();
            while (!exit.IsCompleted && !cancelledLogin)
            {
                if (await Task.WhenAny(exit, Task.Delay(2000)) == exit) break;
                await Refresh();
                if (Ready || deadline.Elapsed >= TimeSpan.FromMinutes(5))
                {
                    if (!child.HasExited) child.Kill(true);
                    break;
                }
            }
            await exit;
            await reads;
            await Refresh();
            if (!Ready && deadline.Elapsed >= TimeSpan.FromMinutes(5)) throw new TimeoutException();
            if (!Ready && !cancelledLogin) throw new EngineError(child.ExitCode != 0 ? $"Claude sign-in failed: exit {child.ExitCode}." :
                "Claude sign-in did not finish. Try again, or run `claude auth login` in PowerShell.");
        }
        catch (TimeoutException) { throw new EngineError("Claude sign-in did not finish within five minutes. Press Sign in with Claude to try again."); }
        finally
        {
            CancelSignIn();
            login = null;
            SignInUrl = null;
            Changed(nameof(SigningIn));
        }
    }
    public void CancelSignIn()
    {
        if (login is { HasExited: false } child) { cancelledLogin = true; child.Kill(true); }
    }
    public void SubmitCode(string code)
    {
        if (login is not { HasExited: false } child || code.Trim().Length == 0) return;
        try { child.StandardInput.WriteLine(code.Trim()); }
        catch (IOException) { /* The browser callback may already have completed. */ }
    }
    public async Task SignOut()
    {
        using var child = Process.Start(Command(["auth", "logout"]))!;
        await Task.WhenAll(child.StandardOutput.ReadToEndAsync(), child.StandardError.ReadToEndAsync(), child.WaitForExitAsync());
        UsageLeft = null;
        UsageWindow = null;
        await Refresh();
    }

    public void Stop(string thread) { if (running.TryGetValue(thread, out var source)) source.Cancel(); }
    public void Close() { CancelSignIn(); foreach (var source in running.Values.ToList()) source.Cancel(); }

    public async Task Send(Thread thread, JsonArray input, string instructions, string? effort)
    {
        if (running.ContainsKey(thread.Id)) throw new EngineError("Wait for Claude or press Stop.");
        using var cancellation = new CancellationTokenSource();
        running[thread.Id] = cancellation;
        var turn = Guid.NewGuid().ToString();
        var text = new StringBuilder();
        string? error = null, final = null;
        var messageId = Guid.NewGuid().ToString();
        var tools = new Dictionary<string, JsonObject>();
        int lastStep = 0, window = 200000;
        static int Tokens(JsonObject? usage) => (usage.Int("input_tokens") ?? 0) + (usage.Int("output_tokens") ?? 0)
            + (usage.Int("cache_creation_input_tokens") ?? 0) + (usage.Int("cache_read_input_tokens") ?? 0);
        bool streamed = false, resultSeen = false;
        void Emit(string name, JsonObject data)
        {
            data["threadId"] = thread.Id;
            data["turnId"] = turn;
            Notify?.Invoke(name, data);
        }
        void Item(string phase, JsonObject item) => Emit("item/" + phase, new() { ["item"] = item.DeepClone() });
        void FinishText()
        {
            if (text.Length == 0) return;
            Item("completed", new() { ["id"] = messageId, ["type"] = "agentMessage", ["text"] = text.ToString() });
            thread.Messages.Add(new("assistant", text.ToString(), turn, []));
            text.Clear();
            messageId = Guid.NewGuid().ToString();
        }
        Emit("turn/started", new() { ["turn"] = new JsonObject { ["id"] = turn } });
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var mcp = new JsonObject { ["mcpServers"] = new JsonObject { ["dighouse"] = new JsonObject {
                ["command"] = ToolsBinary, ["env"] = new JsonObject { ["DIGHOUSE_KEYS"] = Paths.Keys, ["DIGHOUSE_CACHE"] = Paths.Cache,
                    ["DIGHOUSE_PROJECTS_HOME"] = Paths.ProjectsHome, ["DIGHOUSE_GITHUB_HOME"] = Paths.GithubHome, ["PYTHONUTF8"] = "1" }
            } } };
            List<string> args = ["--restricted", "--print", "--input-format", "stream-json", "--output-format", "stream-json", "--include-partial-messages",
                "--verbose", "--mcp-config", mcp.ToJsonString(), "--strict-mcp-config", "--allowedTools", "mcp__dighouse__*,Read,Glob,Grep",
                "--permission-mode", "dontAsk", "--model", thread.Model["claude/".Length..]];
            if (instructions.Length > 0) args.AddRange(["--append-system-prompt", instructions]);
            if (effort is not null) args.AddRange(["--effort", effort]);
            var blocks = new JsonArray();
            if (thread.Session is { } session) args.AddRange(["--resume", session]);
            else if (thread.Messages.Count > 0)
                blocks.Add(new JsonObject { ["type"] = "text", ["text"] = "Earlier messages in this chat:\n" +
                    string.Join("\n", thread.Messages.Select(m => m.Role + ": " + m.Text)) });
            var images = new List<string>();
            foreach (var block in input.OfType<JsonObject>())
            {
                if (block.Str("type") == "localImage" && block.Str("path") is { } path)
                {
                    images.Add(path);
                    var mime = Path.GetExtension(path).ToLowerInvariant() switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
                    blocks.Add(new JsonObject { ["type"] = "image", ["source"] = new JsonObject {
                        ["type"] = "base64", ["media_type"] = mime, ["data"] = Convert.ToBase64String(await File.ReadAllBytesAsync(path)) } });
                }
                else if (block.Str("type") == "text") blocks.Add(block.DeepClone());
            }
            thread.Messages.Add(new("user", string.Join("\n", input.Objs().Select(b => b.Str("text")).OfType<string>()), turn, images));
            Save();
            var payload = new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["role"] = "user", ["content"] = blocks } };
            using var child = Process.Start(Command(args, thread.Folder))!;
            using var stop = cancellation.Token.Register(() => { try { if (!child.HasExited) child.Kill(true); } catch (InvalidOperationException) { } });
            var stderr = child.StandardError.ReadToEndAsync();
            await child.StandardInput.WriteLineAsync(payload.ToJsonString());
            child.StandardInput.Close();
            while (await child.StandardOutput.ReadLineAsync() is { } line)
            {
                var obj = await Task.Run(() => LineParser.Scrub(Json.ParseObject(line)) as JsonObject);
                if (obj is null) continue;
                if (obj.Str("session_id") is { Length: > 0 } sid) thread.Session = sid;
                switch (obj.Str("type"))
                {
                    case "stream_event" when obj.Obj("event") is { } ev && ev.Str("type") == "content_block_delta" &&
                        ev.Obj("delta") is { } change && change.Str("type") == "text_delta" && change.Str("text") is { Length: > 0 } delta:
                        if (text.Length == 0) Item("started", new() { ["type"] = "agentMessage", ["id"] = messageId, ["text"] = "" });
                        streamed = true;
                        text.Append(delta);
                        Emit("item/agentMessage/delta", new() { ["itemId"] = messageId, ["delta"] = delta });
                        break;
                    case "assistant":
                        var message = obj.Obj("message");
                        var step = Tokens(message.Obj("usage"));
                        if (step > 0) lastStep = step;
                        foreach (var block in message.Objs("content"))
                        {
                            if (block.Str("type") != "tool_use" || block.Str("name") is not { } name || name == "ToolSearch" || block.Str("id") is not { } id) continue;
                            FinishText();
                            var ours = name.StartsWith("mcp__dighouse__");
                            tools[id] = new JsonObject { ["id"] = id, ["type"] = ours ? "mcpToolCall" : "commandExecution", ["command"] = name, ["server"] = ours ? "dighouse" : "Claude Code",
                                ["tool"] = ours ? name["mcp__dighouse__".Length..] : name, ["arguments"] = block.At("input")?.DeepClone() };
                            Item("started", tools[id]);
                        }
                        break;
                    case "user":
                        foreach (var block in obj.Obj("message").Objs("content"))
                            if (block.Str("tool_use_id") is { } id && tools.Remove(id, out var tool))
                            {
                                tool["status"] = block.Bool("is_error") == true ? "failed" : "completed";
                                var content = block.At("content");
                                var reply = content.Str() ?? string.Join("\n", content.Objs().Select(c => c.Str("text")).OfType<string>());
                                tool["result"] = new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = reply }) };
                                if (block.Bool("is_error") == true) tool["error"] = new JsonObject { ["message"] = reply };
                                Item("completed", tool);
                            }
                        break;
                    case "result":
                        resultSeen = true;
                        if (lastStep == 0) lastStep = Tokens(obj.Obj("usage"));
                        final = obj.Str("result");
                        if (obj.Bool("is_error") == true) error = final ?? "Claude Code reported an error.";
                        window = obj.Obj("modelUsage")?.FirstOrDefault().Value.Int("contextWindow") ?? window;
                        break;
                    case "rate_limit_event" when (obj.Obj("rate_limit_info") ?? obj).Num("utilization") is { } used:
                        UsageLeft = Math.Clamp((int)Math.Round(used <= 1 ? 100 * (1 - used) : 100 - used), 0, 100);
                        UsageWindow = (obj.Obj("rate_limit_info") ?? obj).Str("rateLimitType");
                        Changed(nameof(UsageLeft));
                        break;
                }
                if (lastStep > 0 && obj.Str("type") is "assistant" or "result")
                    Emit("thread/tokenUsage/updated", new() { ["tokenUsage"] = new JsonObject { ["last"] = new JsonObject { ["totalTokens"] = lastStep }, ["modelContextWindow"] = window } });
            }
            await child.WaitForExitAsync();
            await stderr;
            if (!resultSeen || child.ExitCode != 0) error ??= "Claude Code stopped before completing the turn.";
            if (!streamed && error is null) text.Append(final);
        }
        catch (System.ComponentModel.Win32Exception e) { error = "Could not start Claude Code: " + e.Message; }
        catch (JsonException) { error = "Could not encode the message."; }
        catch (Exception e) when (e is IOException or InvalidOperationException or EngineError) { error = e.Message; }
        finally
        {
            running.Remove(thread.Id);
            FinishText();
            var ended = new JsonObject { ["id"] = turn, ["status"] = cancellation.IsCancellationRequested ? "interrupted" : error is null ? "completed" : "failed" };
            if (!cancellation.IsCancellationRequested && error is not null) ended["error"] = new JsonObject { ["message"] = error };
            Emit("turn/completed", new() { ["turn"] = ended });
            Save();
        }
    }
}
