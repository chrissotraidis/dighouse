namespace Dighouse;

/// One row of the conversation: a single item, or a run of steps folded into one line.
public sealed record ChatBlock(string Id, ChatItem? Item = null, IReadOnlyList<ChatItem>? Steps = null)
{
    /// Fold long runs of steps. While the agent is working, its three latest steps stay visible.
    public static List<ChatBlock> Group(IReadOnlyList<ChatItem> items, bool live)
    {
        var blocks = new List<ChatBlock>();
        var run = new List<ChatItem>();

        void Flush(bool tail)
        {
            var keep = tail && live ? 3 : 0;
            if (run.Count > keep + 3)
            {
                blocks.Add(new ChatBlock("run-" + run[0].Id, Steps: run.Take(run.Count - keep).ToList()));
                blocks.AddRange(run.Skip(run.Count - keep).Select(i => new ChatBlock(i.Id, i)));
            }
            else blocks.AddRange(run.Select(i => new ChatBlock(i.Id, i)));
            run = [];
        }

        foreach (var item in items)
        {
            // Steps with a card (a project made or offered) or a picture stay out of the folded run. A step that failed
            // folds with the rest, and the run's line counts it, so a string of failed searches cannot break the fold apart.
            if (item.Kind == ChatItem.Kinds.Step && item.ProjectPath is null && item.Tool != "suggest_project" && !item.ShowsImage)
            {
                // Waiting on helpers again and again reads as one wait: the latest stands for the ones before it.
                if (item.Tool == "sub-agent" && run.LastOrDefault() is { Tool: "sub-agent" } last && last.Text == item.Text) run[^1] = item;
                else run.Add(item);
            }
            else
            {
                Flush(false);
                blocks.Add(new ChatBlock(item.Id, item));
            }
        }
        Flush(true);
        return blocks;
    }
}

/// When a chat ended on a failure: what happened, in plain words, and what to do next.
public static class Recovery
{
    /// A heading and the advice for an error message from the engine or the model's provider.
    public static (string title, string advice) Explain(string raw)
    {
        var text = raw.ToLowerInvariant();
        bool Has(params string[] words) => words.Any(text.Contains);
        if (Has("not supported when using codex"))
            return ("This model needs a newer Codex engine", "The provider refuses this model to the engine on this PC. Update Codex, then restart Dighouse, or choose another model.");
        if (Has("usage limit", "quota"))
            return ("The usage limit was reached", "Wait until it resets (/status says when), or choose a model that runs through another provider.");
        if (Has("mcp startup", "mcp server"))
            return ("The archaeology tools did not start", "Restart Dighouse. If it happens again, open Settings, where the tools show what went wrong.");
        if (Has("rate limit", "429", "too many requests")) return ("The provider limited this request", raw);
        if (Has("model") && Has("not found", "not supported", "does not exist", "unsupported", "unknown model", "no access", "not available"))
            return ("This model could not run the request", "Choose another model. Looking at tiles needs a model that reads images.");
        if (Has("network", "connection", "timed out", "timeout", "offline", "disconnected", "unreachable", "dns"))
            return ("The connection dropped", "Check that this PC is online, then try again.");
        if (Has("context", "too long", "maximum length", "token limit"))
            return ("The chat is too long for this model", "Type /compact to shorten it, start a new chat, or choose a model with more room.");
        if (Has("unauthorized", "401", "403", "api key", "sign in", "login"))
            return ("The provider refused the request", "Check the model's account or key, or choose another model.");
        return ("That did not work", "The message above says what went wrong. Try again, or choose another model.");
    }
}

/// What the message box makes of the words typed into it.
public static class Typed
{
    static readonly string[] Asks = ["what", "how", "why", "which", "where", "who", "can", "should", "show", "find", "tell", "help", "is", "are", "do", "list"];

    /// Text typed on Home that reads like a place name: short, no question, not a command.
    public static string? Place(string draft)
    {
        var text = draft.Trim();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length is < 1 or > 5 || text.Length < 3 || text.Contains('?') || text.StartsWith('/') || text.StartsWith('@')) return null;
        return Asks.Contains(words[0].ToLowerInvariant()) ? null : text;
    }
}
