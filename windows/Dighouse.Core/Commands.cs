using System.Globalization;
using System.Text.Json.Nodes;

namespace Dighouse;

public enum PickerRequest { Model, Effort }

/// A command typed after "/" in the message box.
/// Argument: what to type after the name, for a command that takes text. Workflow: the workflow this command starts,
/// if it is one. NeedsArgument: whether the command needs its text before it can run.
public sealed record SlashCommand(string Id, string Summary, SlashCommand.Groups Group, string? Argument = null, string? Workflow = null, bool NeedsArgument = false)
{
    public enum Groups { Search, Chat }
    public string Name => "/" + Id;
}

/// The names of the thinking steps. The steps on offer, what each is for and which is the default come from the model list.
public static class EffortWords
{
    public static string Label(string id) => id == "xhigh" ? "Extra high" : id.Length == 0 ? id : char.ToUpperInvariant(id[0]) + id[1..];

    /// The model list's own line about a step, with a mark on the model's default.
    public static string Note(string id, ModelInfo model)
    {
        var note = model.EffortNotes.GetValueOrDefault(id) ?? "";
        var standard = id == model.DefaultEffort ? $"The default for {model.Name}." : "";
        return string.Join(" ", new[] { note.Length == 0 || note.EndsWith('.') ? note : note + ".", standard }.Where(s => s.Length > 0));
    }
}

public static partial class SlashCommands
{
    /// The command name being typed and the text after it, or null when the draft is not a command.
    public static (string name, string argument)? Parse(string draft)
    {
        if (!draft.StartsWith('/') || draft.Contains('\n') || draft.Contains('\r')) return null;
        var body = draft[1..];
        var name = new string(body.TakeWhile(c => !char.IsWhiteSpace(c)).ToArray());
        return (name.ToLowerInvariant(), body[name.Length..].Trim(' ', '\t'));
    }

    /// Commands that fit what has been typed: names that start with it first, then names or descriptions that contain it.
    public static List<SlashCommand> Matches(string draft)
    {
        if (Parse(draft) is not var (name, _)) return [];
        if (draft.Skip(1).Any(char.IsWhiteSpace)) return All.Where(c => c.Id == name).ToList();
        if (name.Length == 0) return [.. All];
        // An exact name comes first, so "/new" and Return starts a new chat rather than a new project.
        var starts = All.Where(c => c.Id.StartsWith(name, StringComparison.Ordinal)).OrderBy(c => c.Id == name ? 0 : 1).ToList();
        // Descriptions only count once a few letters are typed; one letter would match nearly everything.
        var contains = All.Where(c => !starts.Contains(c) && (c.Id.Contains(name) || (name.Length >= 3 && c.Summary.ToLowerInvariant().Contains(name))));
        return [.. starts, .. contains];
    }

    public static string Help
    {
        get
        {
            var lines = new List<string> { "**Commands.** Type / in the message box, then a few letters. Enter runs the highlighted one; Escape closes the list." };
            foreach (var group in new[] { SlashCommand.Groups.Search, SlashCommand.Groups.Chat })
            {
                lines.Add("");
                lines.Add($"**{group}**");
                foreach (var c in All.Where(c => c.Group == group)) lines.Add($"- `{c.Name}{(c.Argument is { } a ? " " + a : "")}` {c.Summary}");
            }
            lines.Add("");
            lines.Add("**Shortcuts**");
            foreach (var (keys, what) in Shortcuts) lines.Add($"- {keys} {what}");
            return string.Join("\n", lines);
        }
    }

    /// The Mac's shortcuts, with Ctrl for ⌘ and the same letters.
    public static readonly (string, string)[] Shortcuts =
    [
        ("Ctrl+K", "Jump to a project, chat, find, page or command"),
        ("Ctrl+N", "New chat"), ("Ctrl+Shift+N", "New project"), ("Ctrl+O", "Open a project folder"), ("Ctrl+Shift+E", "Export the project to share"),
        ("Ctrl+0", "Home"), ("Ctrl+T", "Toolbox"), ("Ctrl+,", "Settings"), ("Ctrl+Shift+F", "Find a chat by its words"),
        ("Ctrl+Alt+S", "Show or hide the sidebar"), ("Ctrl+1, Ctrl+2, Ctrl+3", "Chat only, chat and workspace, workspace only"),
        ("Ctrl++, Ctrl+−", "Bigger or smaller text"),
        ("F11", "Full screen"),
        ("Ctrl+R", "Review the finds"), ("Ctrl+Shift+R", "The research record"),
        ("Ctrl+.", "Stop the run"), ("Ctrl+/", "This list"), ("/", "Commands, in the message box"), ("@", "Mention a find, tile, source or file"),
        ("1 to 4, ← →", "Decide and move between finds, in the review"),
    ];
}

public sealed partial class AppState
{
    /// Why a command cannot run here, or null when it can.
    public string? Unavailable(SlashCommand c)
    {
        if (c.Workflow is { } id && ToolGuide.Workflows.FirstOrDefault(w => w.Id == id) is { } flow)
        {
            var s = State(flow);
            if (s.ready) return null;
            return s.note == "Done" ? "Nothing left to do" : s.note.Length == 0 ? "Not ready yet" : s.note;
        }
        var hasChat = Chat.Active is not null;
        switch (c.Id)
        {
            case "rename" or "archive": return hasChat ? null : "Start a chat first";
            case "fork" or "compact":
                if (!hasChat) return "Start a chat first";
                return Chat.Running ? "Wait for the run to finish" : null;
            case "undo":
                if (Chat.Running) return "Stop the run first";
                return Chat.Items.Any(i => i.Kind == ChatItem.Kinds.User) ? null : "Nothing to take back";
            case "goal": return Chat.Running ? "Wait for the run to finish" : null;
            case "make-project":
                if (Store.Current is not null) return "This chat is already in a project";
                return Chat.Running ? "Wait for the run to finish" : null;
            case "publish": return Store.Current is null ? "Needs a project" : null;
            case "review": return Store.Candidates.Count == 0 ? "Needs finds" : null;
            default: return null;
        }
    }

    /// A command that cannot run says so in the chat, with what to do, instead of doing nothing.
    public void ExplainUnavailable(SlashCommand c, string reason)
    {
        Route = Route.Chat;
        if (reason == "Second model refused")
        {
            Chat.Note($"{c.Name} can't run: {SecondModelName} refused the last second opinion. Choose another model in Settings, Account and models, then try again.");
            return;
        }
        if (reason == "This chat is already in a project")
        {
            Chat.Note($"This chat is already in a project, so {c.Name} has nothing to do. To start another project, use /new-project.");
            return;
        }
        if (reason is "Nothing left to do" or "All decided" or "Running now" || reason.StartsWith("0 "))
        {
            Chat.Note(reason == "Running now" ? $"{c.Name} is already running." : $"{c.Name} has nothing left to do in this project.");
            return;
        }
        var next = "";
        if ((c.Workflow is not null || reason == "Needs a project") && Store.Current is null)
            next = " It works inside a project: start one with /new-project, or open one from the sidebar.";
        else if (reason == "Needs the ground" || reason.Contains("ground", StringComparison.OrdinalIgnoreCase)) next = " Run /ground first.";
        else if (reason.Contains("finds", StringComparison.OrdinalIgnoreCase)) next = " Run /look first, so the agent can mark finds.";
        Chat.Note($"{c.Name} can't run yet: {char.ToLowerInvariant(reason[0]) + reason[1..]}.{next}");
    }

    /// Run a command with the text typed after it.
    public void Perform(SlashCommand c, string argument)
    {
        if (c.Workflow is { } id && ToolGuide.Workflows.FirstOrDefault(w => w.Id == id) is { } flow)
        {
            if (argument.Length == 0 || flow.Id == "second") Run(flow); else Ask(flow.Prompt + "\n\n" + argument, flow.Title);
            return;
        }
        var thread = Chat.Threads.Concat(Chat.GeneralThreads).FirstOrDefault(t => t.Id == Chat.Active);
        switch (c.Id)
        {
            case "whatis": WhatIs(argument); break;
            case "new-project": StartProject(); break;
            case "make-project": MakeProject(); break;
            case "publish": ShowPublishing(); break;
            case "review": Reviewing = true; break;
            case "new": NewChat(inProject: true); break;
            case "model": PickerRequest = Dighouse.PickerRequest.Model; break;
            case "effort": PickerRequest = Dighouse.PickerRequest.Effort; break;
            case "rename":
                if (thread is null) return;
                if (argument.Length == 0) RenameRequest = thread; else _ = Chat.Rename(thread, argument);
                break;
            case "fork": _ = Chat.Fork(); break;
            case "undo": _ = TakeBack(); break;
            case "compact": _ = Chat.Compact(); break;
            case "goal":
                Route = Route.Chat;
                if (argument.Length > 0) { _ = Chat.SetGoal(argument); return; }
                if (Chat.Active is { } active && Chat.Goals.Contains(active))
                    Chat.Note("A goal is already running in this chat. The agent keeps going until it is done; Ctrl+. stops it.");
                else if (Chat.Items.LastOrDefault(i => i.Kind == ChatItem.Kinds.User)?.Text.Trim() is { Length: > 0 } last)
                    _ = Chat.SetGoal(last);
                else
                    Chat.Note("Type what to finish after /goal, for example: /goal search this area and report every find. Or send a message first, then type /goal to keep going on it.");
                break;
            case "status": _ = ShowStatus(); break;
            case "archive": if (thread is not null) _ = Chat.Archive(thread); break;
            case "help": Route = Route.Chat; Chat.Note(SlashCommands.Help); break;
        }
    }

    /// Take back the last message and its answer, and put the message in the box to change.
    public async Task TakeBack()
    {
        if (await Chat.Undo() is { } text) Chat.Draft = text;
    }

    /// What the chat runs on and how much is left, written into the chat.
    public async Task ShowStatus()
    {
        Route = Route.Chat;
        var lines = new List<string>
        {
            "**Status**",
            $"- Model: {ModelName}{(ActiveEffort is { } effort ? ", thinking " + EffortWords.Label(effort).ToLowerInvariant() : "")}",
            $"- Project: {Store.Current?.Name ?? "none (a general chat)"}",
        };
        if (Chat.Active is { } id && Chat.Usage.TryGetValue(id, out var use))
        {
            lines.Add(use.window is > 0
                ? $"- This chat: {use.used:N0} of {use.window:N0} tokens of context used ({(int)Math.Round((double)use.used / use.window.Value * 100)}%)"
                : $"- This chat: {use.used:N0} tokens of context used");
        }
        else
        {
            lines.Add(Chat.Items.Any(i => i.Kind == ChatItem.Kinds.User) ? "- This chat: the engine reports this after the next message" : "- This chat: nothing sent yet");
        }
        lines.AddRange(await UsageLines());
        Chat.Note(string.Join("\n", lines));
    }

    /// The account's usage left, as the engine reports it.
    public async Task<List<string>> UsageLines()
    {
        if ((await Engine.Try("account/rateLimits/read")).Obj("rateLimits") is not { } limits) return ["- Usage left: the engine did not say"];
        string? Line(string key)
        {
            if (limits.Obj(key) is not { } window || window.Int("usedPercent") is not { } used) return null;
            var minutes = window.Int("windowDurationMins") ?? 0;
            var label = minutes >= 10_080 ? "this week" : minutes >= 1_440 ? $"the next {minutes / 1_440} days" : minutes > 0 ? $"the next {Math.Max(1, minutes / 60)} hours" : "this period";
            var text = $"- Usage for {label}: {Math.Max(0, 100 - used)}% left";
            if (window.Num("resetsAt") is { } resets)
                text += ", resets " + DateTimeOffset.FromUnixTimeSeconds((long)resets).LocalDateTime.ToString("MMM d, yyyy 'at' h:mm tt", CultureInfo.CurrentCulture);
            return text;
        }
        var lines = new[] { Line("primary"), Line("secondary") }.OfType<string>().ToList();
        return lines.Count == 0 ? ["- Usage left: not reported for this account"] : lines;
    }
}
