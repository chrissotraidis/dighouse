using System.Text.Json.Nodes;

namespace Dighouse;

/// The toolkit in plain words. One source for the Toolbox page, the workflow menu, the welcome guide and the chat's step lines.
/// The lists themselves are in ToolGuide.Data.cs, which is written from ToolGuide.swift.
public static partial class ToolGuide
{
    public sealed record Tool(string Name, string Title, string Does)
    {
        public string Id => Name;
    }

    /// One stage of a search: what happens, why it matters, and the tools that do it.
    /// Image is a picture from the tour folder, or "reveal" for the forest and bare-ground pair. Flow is the workflow that runs this stage.
    public sealed record Pack(string Title, string Short, string Icon, string Summary, string Why, string? Image, string Flow, Tool[] Tools)
    {
        public string Id => Title;
    }

    public sealed record Handoff(string Who, string Does);

    public enum Scope { General, Project }

    public sealed record Workflow(string Id, string Title, string Icon, string Summary, string Prompt, Scope Scope, Handoff[] Steps);

    /// Reach is where its data reaches, in a few words. Image, Caption and Ask are a picture made from this source, what it
    /// shows, and a question that puts the source to work. AlsoProbe is a second part of the service that some tools need,
    /// and AlsoNote what stops working when only that part is down. The part counts as up when any of its addresses answers.
    public sealed record DataSource(string Name, string What, string Reach, string Gives, string UsedFor, string Url, string Probe,
                                    string Image = "", string Caption = "", string Ask = "", string[]? AlsoProbe = null, string AlsoNote = "")
    {
        public string Id => Name;
    }

    /// A tool the person's Codex setup already has, in plain words. TryIt is one request a person could make with it, in their own words.
    public sealed record Addon(string Title, string Icon, string Use, string TryIt);

    public static int ToolCount => Packs.Sum(p => p.Tools.Length);

    public static IEnumerable<DataSource> AllSources => Sources.Concat(MoreSources);

    /// The workflow a message was sent by, so the chat can show its name rather than its full instructions.
    public static Workflow? WorkflowSentAs(string text)
    {
        // A whole search, as it is asked for now and as it was asked for before it ended with a report.
        if (text.StartsWith("Run the whole search for this project", StringComparison.Ordinal)) return Workflows.FirstOrDefault(w => w.Id == "full");
        // "What should I research?", as it is asked for now and as it was asked for before it ended with an offer.
        if (text.StartsWith("I want to contribute but do not know what to research", StringComparison.Ordinal)) return Workflows.FirstOrDefault(w => w.Id == "research");
        return Workflows.Append(CarryOn).Where(w => w.Prompt.Length > 0 && text.StartsWith(w.Prompt, StringComparison.Ordinal)).MaxBy(w => w.Prompt.Length);
    }

    /// A step line for the chat: an icon and a sentence for one tool call.
    public static (string icon, string text) Describe(string tool, JsonObject a)
    {
        string s(string key) => a.Str(key) ?? "";
        var tile = s("tile").Split('-').Last();
        var style = s("style").Length == 0 ? "" : ", " + s("style").Replace("_", " ");
        return tool switch
        {
            "find_place" => ("mappin.and.ellipse", $"Looked up {s("query")}"),
            "open_surveys" => ("dig.grid", "Read the open survey catalog"),
            "find_gaps" => ("square.grid.3x3.topleft.filled", "Ranked a region by open lidar and recorded sites"),
            "open_resources" => ("building.columns", "Listed the open archives"),
            "search_records" => ("dig.sieve", $"Searched published records: {s("query")}"),
            "survey_area" => ("binoculars", "Sized up an area: lidar coverage and recorded sites"),
            "init_project" => ("folder.badge.plus", $"Created the project {s("name")}"),
            "suggest_project" => ("folder.badge.plus", $"Offered a project: {s("name")}"),
            "find_data" => ("magnifyingglass", "Looked for open lidar over the area"),
            "import_terrain" => ("tray.and.arrow.down", "Added your own file"),
            "add_points" => ("mappin.and.ellipse", "Added your own points"),
            "follow_height" => ("water.waves", "Shaded the ground below a height"),
            "export_ground" => ("square.and.arrow.up", "Saved the ground for mapping software"),
            "suggest_decision" => ("dig.brush", $"Suggested a decision for {s("candidate")}"),
            "fetch_terrain" => ("arrow.down.circle", $"Fetched the ground from {s("dataset").Split(':').Last()}"),
            "view_terrain" => ("dig.mound", "Looked at all of the ground"),
            "make_tiles" => ("dig.grid", "Cut the ground into tiles"),
            "next_tiles" => ("dig.grid", "Picked the next tiles"),
            "view_tile" => ("eye", $"Looked at tile {tile}{style}"),
            "record_verdict" => ("checkmark", $"Tile {tile}: {s("verdict")}"),
            "flag_candidate" => ("flag", $"Marked a find: {s("name")}"),
            "cut_section" => ("dig.layers", "Cut a slice" + (s("candidate").Length == 0 ? $" on tile {tile}" : $" through {s("candidate")}")),
            "second_look" => ("person.2", $"Second opinion on {s("candidate")} by {s("model")}"),
            "check_modern" => ("building.2", $"Checked open maps near {s("candidate")}"),
            "compare_flights" => ("clock.arrow.circlepath", $"Compared two flights over {s("candidate")}"),
            "old_map_views" => ("map", $"Cut the old maps beside the ground at {s("candidate")}"),
            "check_finds" => ("dig.layers", "Checked " + (s("candidates").Length == 0 || s("candidates") == "all" ? "every open find" : s("candidates")) + ": slices, shapes, open maps"),
            "search_literature" => ("dig.sieve", $"Searched the literature: {s("query")}"),
            "read_source" => ("doc.text.magnifyingglass", $"Opened a source: {(Uri.TryCreate(s("url"), UriKind.Absolute, out var url) && url.Host.Length > 0 ? url.Host : s("url"))}"),
            "log_source" => ("text.book.closed", $"Logged a source ({s("status").Replace("_", " ")}): {s("title")}"),
            "add_evidence" => ("plus", $"Added evidence to {s("candidate")}"),
            "set_status" => ("checkmark.seal", $"Marked {s("candidate")} as {(Candidate.Labels.TryGetValue(s("status"), out var label) ? label.ToLowerInvariant() : s("status"))}"),
            "list_candidates" => ("list.bullet", "Reviewed the finds"),
            "add_control" => ("scope", $"Registered a control: {s("name")}"),
            "write_summary" => ("doc.richtext", "Wrote the run summary"),
            "write_report" => ("doc.richtext", "Wrote the search report"),
            "document_project" => ("book.closed", "Updated the research record"),
            "list_tests" => ("checklist", "Listed the test sites"),
            "feature_guide" => ("book", "Read the feature guide"),
            "find_mounds" => ("smallcircle.filled.circle", "Measured small mounds"),
            "add_measured_rises" => ("smallcircle.filled.circle", "Added measured rises as finds"),
            "check_old_maps" => ("map", $"Checked old maps near {s("candidate")}"),
            "record_old_maps" => ("map", $"Filed the old maps for {s("candidate")}"),
            "shape_check" => ("smallcircle.filled.circle", $"Measured the shape of {s("candidate")}"),
            "view_source_page" => ("doc.text.magnifyingglass", "Looked at a page of a source"),
            "render_tiles" => ("dig.grid", "Drew the tiles"),
            "export_finds" => ("square.and.arrow.up", "Exported the finds"),
            "second_look_failed" => ("person.2", $"No second opinion on {s("candidate")}"),
            "start_from_chat" => ("folder.badge.plus", "Wrote the chat into the project"),
            "check_before_publishing" => ("checkmark.shield", "Checked the project before publishing"),
            "calibration_site" => ("scope", "Picked a calibration site"),
            "record_calibration" => ("checkmark.seal", "Recorded the calibration"),
            "start_calibration" => ("eye.slash", "Started the calibration test"),
            "quick_look" => ("eye", s("place").Length == 0 ? "Took a quick look" : $"Took a quick look at {s("place")}"),
            "start_test" => ("eye.slash", "Started a blind test"),
            "score_test" => ("target", "Scored the blind test"),
            "run_status" => ("gauge", "Checked the run status"),
            _ => ("dig.trowel", tool),
        };
    }
}
