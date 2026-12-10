using System.Text;
using System.Text.Json.Nodes;

namespace Dighouse;

/// Register Dighouse with the official Claude Code CLI.
public static class ClaudeCode
{
    internal static System.Diagnostics.ProcessStartInfo Command(string command, IEnumerable<string> args, string path = "", string? folder = null)
    {
        var words = File.Exists(command) ? [command] : Engine.Words(command);
        if (words.Count == 0) throw new EngineError("Install Claude Code first.");
        var binary = words[0];
        args = words.Skip(1).Concat(args);
        var env = Shell.CleanEnvironment();
        if (path.Length > 0) env["PATH"] = path;
        // npm's Windows launcher is a batch file. Invoke its JS entry point with
        // node directly so chat text and paths never pass through cmd.exe.
        if (Path.GetExtension(binary).Equals(".cmd", StringComparison.OrdinalIgnoreCase))
        {
            var package = Path.Combine(Path.GetDirectoryName(binary)!, "node_modules", "@anthropic-ai", "claude-code");
            var cli = Shell.Existing([Path.Combine(package, "cli.js"), Path.Combine(package, "cli-wrapper.cjs")]);
            if (cli is null) throw new EngineError("Install the native Claude Code CLI.");
            args = new[] { cli }.Concat(args);
            binary = Shell.OnPath("node", path.Length == 0 ? null : path) ?? throw new EngineError("Claude Code needs Node.js.");
        }
        return Shell.Quiet(binary, args, env, folder);
    }

    internal static async Task<(int code, string output)> Run(string binary, IEnumerable<string> args, string path = "")
    {
        try { return await Shell.Run(Command(binary, args, path)); }
        catch (EngineError e) { return (-1, e.Message); }
    }

    // A person's Check button sends one test image directly to the selected provider.
    public static async Task<(bool, string)> DescribeDirect(string id, string picture)
    {
        if (!File.Exists(picture)) return (false, "The test picture is missing.");
        const string question = "This is a lidar picture of bare ground. In one short sentence, what does it show?";
        var parts = id.Split('/', 2);
        if (parts.Length != 2) return (false, "Unsupported direct model.");
        bool openai = parts[0] == "openai", anthropic = parts[0] == "anthropic";
        Uri? endpoint = null;
        if (openai) endpoint = new("https://api.openai.com/v1/responses");
        else if (anthropic) endpoint = new("https://api.anthropic.com/v1/messages");
        else if (parts[0] == "local" && Keys.LocalUrl(Keys.Read("local_base_url")) is { } local)
            endpoint = new(local.AbsoluteUri.TrimEnd('/') + "/chat/completions");
        if (endpoint is null) return (false, "Unsupported direct model.");
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        if (openai || anthropic)
        {
            var key = Keys.Read(parts[0] + "_api_key");
            if (key.Length == 0) return (false, openai ? "Add an OpenAI API key first." : "Add an Anthropic API key under Claude first.");
            if (anthropic) { request.Headers.Add("x-api-key", key); request.Headers.Add("anthropic-version", "2023-06-01"); }
            else request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
        }
        try
        {
            var data = Convert.ToBase64String(await File.ReadAllBytesAsync(picture));
            var uri = "data:image/jpeg;base64," + data;
            var image = anthropic ? new JsonObject { ["type"] = "image", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = "image/jpeg", ["data"] = data } }
                : openai ? new JsonObject { ["type"] = "input_image", ["image_url"] = uri }
                : new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = uri } };
            var content = new JsonArray(new JsonObject { ["type"] = openai ? "input_text" : "text", ["text"] = question }, image);
            var body = new JsonObject { ["model"] = parts[1], [openai ? "input" : "messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = content }) };
            if (!openai) body["max_tokens"] = 180;
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var web = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(45) };
            using var response = await web.SendAsync(request);
            var reply = Json.ParseObject(await response.Content.ReadAsStringAsync());
            var status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode) return (false, reply.Obj("error").Str("message") ??
                (anthropic ? $"Anthropic answered {status}." : openai ? $"OpenAI answered {status}." : $"Local server answered {status}."));
            var text = anthropic ? string.Concat(reply.Objs("content").Select(c => c.Str("text")))
                : openai ? reply.Str("output_text") ?? string.Concat(reply.Objs("output").SelectMany(o => o.Objs("content")).Select(c => c.Str("text")))
                : reply.Objs("choices").FirstOrDefault().Obj("message").Str("content");
            return string.IsNullOrWhiteSpace(text) ? (false, "No answer.") : (true, text.Trim());
        }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException)
        { return (false, parts[0] == "local" ? $"Could not reach the local server: {e.Message}" : e.Message); }
    }

    /// Whether Claude Code has Dighouse's tool server.
    public static async Task<bool> Connected(string claude) => (await Run(claude, ["mcp", "get", "dighouse"])).code == 0;

    static string SkillFile => Path.Combine(Paths.Home, ".claude", "skills", "dighouse", "SKILL.md");

    static string Start(string text, int count) => text.Trim() is var t && t.Length > count ? t[..count] : text.Trim();

    /// Give Claude Code, for this person, Dighouse's tool server and its search guide as a skill. Returns a problem in
    /// words, or null. A guide already there is kept, unless it is Dighouse's own.
    public static async Task<string?> Connect(string claude, string tools, string skill)
    {
        var add = await Run(claude, ["mcp", "add", "--scope", "user", "dighouse",
                                           "-e", $"DIGHOUSE_PROJECTS_HOME={Paths.ProjectsHome}", "-e", $"DIGHOUSE_KEYS={Paths.Keys}", "-e", "PYTHONUTF8=1", "--", tools]);
        if (add.code != 0) return "Claude Code did not take the tools: " + Start(add.output, 200);
        string existing;
        try { existing = File.ReadAllText(SkillFile, Encoding.UTF8); } catch (IOException) { existing = ""; }
        if (skill.Length > 0 && (existing.Length == 0 || existing.Contains("name: dighouse")))
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SkillFile)!);
                File.WriteAllText(SkillFile, skill, new UTF8Encoding(false));
            }
            catch (IOException) { }
        }
        return null;
    }

    /// Take the tool server out of Claude Code, and move Dighouse's guide aside.
    public static async Task<string?> Disconnect(string claude)
    {
        var remove = await Run(claude, ["mcp", "remove", "--scope", "user", "dighouse"]);
        try
        {
            if (File.Exists(SkillFile) && File.ReadAllText(SkillFile, Encoding.UTF8).Contains("name: dighouse")) Setup.MoveAside(Path.GetDirectoryName(SkillFile)!);
        }
        catch (IOException) { }
        return remove.code == 0 ? null : "Claude Code did not remove the tools: " + Start(remove.output, 200);
    }
}
