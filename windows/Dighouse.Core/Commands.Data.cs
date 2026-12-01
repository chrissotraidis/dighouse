// Written by scripts/port_swift_data.py from app/Sources/Dighouse/Commands.swift. Do not edit it here:
// change the list in the Swift file, run the script, and commit both.

namespace Dighouse;

public static partial class SlashCommands
{
    public static readonly SlashCommand[] All = [
        new SlashCommand(Id: "research", Summary: "Find where a search is worth doing, and get three proposals", Group: SlashCommand.Groups.Search, Workflow: "research"),
        new SlashCommand(Id: "whatis", Summary: "What is this? A quick look at a place, without a project", Group: SlashCommand.Groups.Search, Argument: "place", NeedsArgument: true),
        new SlashCommand(Id: "new-project", Summary: "Start a project on a place", Group: SlashCommand.Groups.Search),
        new SlashCommand(Id: "make-project", Summary: "Make this chat a project: it moves into the project's own folder", Group: SlashCommand.Groups.Search),
        new SlashCommand(Id: "publish", Summary: "Publish the project to a private GitHub repository, after checking no location leaves this PC", Group: SlashCommand.Groups.Search),
        new SlashCommand(Id: "investigate", Summary: "Find and report back: the whole search in one go, ending with a report", Group: SlashCommand.Groups.Search, Workflow: "full"),
        new SlashCommand(Id: "ground", Summary: "Find open lidar for the project and build the bare ground", Group: SlashCommand.Groups.Search, Workflow: "terrain"),
        new SlashCommand(Id: "look", Summary: "Look at every tile nobody has looked at yet", Group: SlashCommand.Groups.Search, Workflow: "screen"),
        new SlashCommand(Id: "check", Summary: "Cut a slice through each find and check open maps", Group: SlashCommand.Groups.Search, Workflow: "check"),
        new SlashCommand(Id: "second-opinion", Summary: "Ask a different model about each find", Group: SlashCommand.Groups.Search, Workflow: "second"),
        new SlashCommand(Id: "sources", Summary: "Search what is published and log every source", Group: SlashCommand.Groups.Search, Workflow: "prior"),
        new SlashCommand(Id: "decide", Summary: "Have the agent suggest what each find is", Group: SlashCommand.Groups.Search, Workflow: "decide"),
        new SlashCommand(Id: "review", Summary: "Go through the finds one at a time and decide each", Group: SlashCommand.Groups.Search),
        new SlashCommand(Id: "report", Summary: "Draft a report for the heritage authority", Group: SlashCommand.Groups.Search, Workflow: "report"),
        new SlashCommand(Id: "new", Summary: "Start a new chat", Group: SlashCommand.Groups.Chat),
        new SlashCommand(Id: "model", Summary: "Choose the model", Group: SlashCommand.Groups.Chat),
        new SlashCommand(Id: "effort", Summary: "Choose how hard the model thinks", Group: SlashCommand.Groups.Chat),
        new SlashCommand(Id: "rename", Summary: "Rename this chat", Group: SlashCommand.Groups.Chat, Argument: "name"),
        new SlashCommand(Id: "fork", Summary: "Copy this chat into a new one, to try something else", Group: SlashCommand.Groups.Chat),
        new SlashCommand(Id: "undo", Summary: "Take back your last message and its answer", Group: SlashCommand.Groups.Chat),
        new SlashCommand(Id: "compact", Summary: "Shorten this chat so the model has room to keep going", Group: SlashCommand.Groups.Chat),
        new SlashCommand(Id: "goal", Summary: "Keep working, turn after turn, until this is done. Alone, it uses your last message", Group: SlashCommand.Groups.Chat, Argument: "what to finish"),
        new SlashCommand(Id: "status", Summary: "Show the model, how full the chat is, and your usage left", Group: SlashCommand.Groups.Chat),
        new SlashCommand(Id: "archive", Summary: "Archive this chat", Group: SlashCommand.Groups.Chat),
        new SlashCommand(Id: "help", Summary: "List every command and shortcut", Group: SlashCommand.Groups.Chat),
    ];
}
