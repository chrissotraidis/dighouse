using System.Text;
using System.Text.Json.Nodes;

namespace Dighouse;

/// Claude Code, used for second opinions on the person's own Claude plan (EASE_LOOP E5). It is run with no tools, no
/// tool servers, none of the person's settings, hooks or memory, and no saved session, so the model sees only what it is
/// sent. The tools ask it in the same way for a find (src/dighouse/review.py); this is the check in Settings.
public static class ClaudeCode
{
    /// The model's alias for Claude Code: "claude-code/claude-sonnet" is "sonnet".
    public static string Alias(string id) => id["claude-code/".Length..].Replace("claude-", "");

    /// Ask a Claude model through Claude Code what one lidar picture shows, to see that it answers and reads images.
    public static async Task<(bool ok, string text)> Describe(string claude, string model, string picture)
    {
        byte[] data;
        try { data = await File.ReadAllBytesAsync(picture); } catch (IOException) { return (false, "The test picture is missing."); }
        var message = new JsonObject
        {
            ["type"] = "user",
            ["message"] = new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonArray(
                    new JsonObject { ["type"] = "text", ["text"] = "This is a lidar picture of bare ground. In one short sentence, what does it show?" },
                    new JsonObject { ["type"] = "image", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = "image/jpeg", ["data"] = Convert.ToBase64String(data) } }),
            },
        };
        var run = await Shell.Run(claude, ["-p", "--safe-mode", "--tools", "", "--strict-mcp-config", "--no-session-persistence",
                                           "--model", Alias(model), "--input-format", "stream-json", "--output-format", "stream-json", "--verbose"],
                                  folder: Path.GetTempPath(), input: message.ToJsonString() + "\n");
        var result = run.output.Split('\n').Reverse().Select(Json.ParseObject).FirstOrDefault(o => o.Str("type") == "result");
        if (result is null) return (false, (run.output.Length > 200 ? run.output[^200..] : run.output).Trim());
        var text = (result.Str("result") ?? "").Trim();
        var failed = result.Bool("is_error") == true || text.Length == 0;
        if (failed && (text.ToLowerInvariant().Contains("authenticat") || text.Contains("/login")))
            return (false, "Claude Code is not signed in. In PowerShell, run claude and sign in with /login, then check again.");
        return (!failed, text.Length == 0 ? "No answer." : text);
    }

    /// Whether Claude Code has Dighouse's tool server.
    public static async Task<bool> Connected(string claude) => (await Shell.Run(claude, ["mcp", "get", "dighouse"])).code == 0;

    static string SkillFile => Path.Combine(Paths.Home, ".claude", "skills", "dighouse", "SKILL.md");

    static string Start(string text, int count) => text.Trim() is var t && t.Length > count ? t[..count] : text.Trim();

    /// Give Claude Code, for this person, Dighouse's tool server and its search guide as a skill. Returns a problem in
    /// words, or null. A guide already there is kept, unless it is Dighouse's own.
    public static async Task<string?> Connect(string claude, string tools, string skill)
    {
        var add = await Shell.Run(claude, ["mcp", "add", "--scope", "user", "dighouse",
                                           "-e", $"DIGHOUSE_PROJECTS_HOME={Paths.ProjectsHome}", "-e", $"DIGHOUSE_CLAUDE={claude}", "-e", "PYTHONUTF8=1", "--", tools]);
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
        var remove = await Shell.Run(claude, ["mcp", "remove", "--scope", "user", "dighouse"]);
        try
        {
            if (File.Exists(SkillFile) && File.ReadAllText(SkillFile, Encoding.UTF8).Contains("name: dighouse")) Setup.MoveAside(Path.GetDirectoryName(SkillFile)!);
        }
        catch (IOException) { }
        return remove.code == 0 ? null : "Claude Code did not remove the tools: " + Start(remove.output, 200);
    }
}
