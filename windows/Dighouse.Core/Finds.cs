using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Dighouse;

// What the app shows: the types in the second half of Core.swift.

public sealed record ModelInfo(string Id, string Name, bool ReadsImages, bool HearsAudio, bool IsDefault, IReadOnlyList<string> Efforts, string? DefaultEffort)
{
    /// What the model list says each thinking step is for, by step.
    public IReadOnlyDictionary<string, string> EffortNotes { get; init; } = new Dictionary<string, string>();

    public static bool Unsupported(string id) => id.Contains('/') ||
        new[] { "gemini", "google", "antigravity" }.Any(s => id.Contains(s, StringComparison.OrdinalIgnoreCase));

    public static readonly string[] SecondOpinionOrder = ["anthropic/claude-sonnet-5-5", "openai/gpt-6-luna", "gpt-6-luna"];
    public static ModelInfo Vision(string id, string name) => new(id, name, true, false, false, [], null);
    public static readonly ModelInfo[] ClaudeCode = [
        ClaudeModel("sonnet", "Claude Sonnet 5.5", "medium", "Fast replies for quick checks.", "Balanced for everyday searches.", "Deeper reasoning on tricky ground."),
        ClaudeModel("haiku", "Claude Haiku 5.5", "low", "Fastest and lightest on usage.", "Balanced.", "More thorough."),
        ClaudeModel("opus", "Claude Opus 5.5", "medium", "Lighter Opus reasoning.", "Strongest reasoning on complex sites.", "Deepest analysis (uses plan quota fastest).")
    ];
    static ModelInfo ClaudeModel(string alias, string name, string effort, string low, string medium, string high) =>
        new("claude/" + alias, name, true, false, alias == "sonnet", ["low", "medium", "high"], effort)
        { EffortNotes = new Dictionary<string,string> { ["low"] = low, ["medium"] = medium, ["high"] = high } };
    public static bool ViaClaudeCode(string id) => id.StartsWith("claude/");
    public static bool Direct(string id) => id.StartsWith("openai/") || id.StartsWith("anthropic/") || id.StartsWith("local/");

    /// Who makes a model, from its id: "anthropic/claude-sonnet-5-5" and "primary/gpt-6-luna" give "claude" and "gpt".
    public static string Maker(string id) => id.Split('/').Last().Split('-').First().ToLowerInvariant();
}

public sealed record ProjectRef([property: JsonPropertyName("path")] string Path, [property: JsonPropertyName("name")] string Name)
{
    [JsonIgnore] public string Id => Path;
}

public sealed record Terrain(string Id, string Dataset, double AreaKm2, double GroundPerM2)
{
    public double Res { get; init; } = 0.5;
    /// The corner and far corner of the terrain in its own metres, and the coordinate system they are in.
    public IReadOnlyList<double> Box { get; init; } = [];
    public int Epsg { get; init; }
    public string Source { get; init; } = "";
    public string Collected { get; init; } = "";
    public string File { get; init; } = "";
    public string? Points { get; init; }
    /// The area of the project this ground belongs to, when the agent named it (such as "Perry A1").
    public string? Area { get; init; }
    /// Its box in degrees: west, south, east, north. Empty for ground fetched before areas were kept.
    public IReadOnlyList<double> LonLat { get; init; } = [];

    /// The survey's name, without the "usgs:" or "own:" in front.
    public string Name => Dataset.Contains(':') ? Dataset[(Dataset.IndexOf(':') + 1)..] : Dataset;
    public bool IsOwn => Dataset.StartsWith("own:");
}

public sealed record Tile(string Id, string Terrain, int Row, int Col, int Rows, int Cols, string Status, string? Verdict, string? Note, string? Model)
{
    public string Short => Id.Split('-').Last();
}

public sealed class Source
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Title { get; }
    public string Status { get; }
    public string Finding { get; }
    public string Link { get; }

    public Source(string title, string status, string finding, string link = "")
    {
        (Title, Status, Finding, Link) = (title, status, finding, Readable(link));
    }

    /// "could_not_open" reads "Could not open".
    public string StatusLabel
    {
        get
        {
            var words = Status.Replace("_", " ");
            return words.Length == 0 ? "" : char.ToUpperInvariant(words[0]) + words[1..];
        }
    }

    /// The site the link goes to, such as "doi.org" or "mesoweb.com".
    public string Host => Uri.TryCreate(Link, UriKind.Absolute, out var url) ? url.Host.Replace("www.", "") : "";

    /// The page a person reads for a link an agent copied from a data service: a DOI from DataCite or Crossref's
    /// API goes to doi.org, an OpenAlex work to its page. Older records hold such links, so they are mended here.
    public static string Readable(string link)
    {
        if (!Uri.TryCreate(link.Trim(' '), UriKind.Absolute, out var url) || url.Host.Length == 0) return link;
        var host = url.Host.ToLowerInvariant();
        var path = Uri.UnescapeDataString(url.AbsolutePath);
        string? Doi(string prefix)
        {
            var at = path.IndexOf(prefix, StringComparison.Ordinal);
            if (at < 0) return null;
            var rest = path[(at + prefix.Length)..];
            return rest.StartsWith("10.") ? "https://doi.org/" + rest : null;
        }
        if (host == "api.datacite.org" && Doi("/dois/") is { } a) return a;
        if (host == "api.crossref.org" && Doi("/works/") is { } b) return b;
        if (host == "api.openalex.org" && path.StartsWith("/works/"))
        {
            var id = path["/works/".Length..];
            if (id.StartsWith("https://doi.org/", StringComparison.OrdinalIgnoreCase)) return id;
            if (id.StartsWith("doi:", StringComparison.OrdinalIgnoreCase)) return "https://doi.org/" + id[4..];
            return "https://openalex.org/" + id;
        }
        return link;
    }
}

/// One of the person's own points, from a CSV: its name and where it sits on its tile. Off the ground, it has no tile.
public sealed record OwnPoint(int Id, string Name, string? Tile, double X, double Y);

public sealed record Likely(string Status, string Reason, string By);

public sealed record Progress(string Date, string Step, string By, string Note);

/// Where the Records list puts a find: by what it probably is, so the obvious ones can be confirmed together.
public enum Group { Closer, LookAgain, Open, Published, NotAncient, Layer, Decided }

public static class GroupWords
{
    static readonly string[] Titles = ["Worth a closer look", "Look again", "No suggestion yet", "Already published", "Modern or natural", "Kept on the map", "Decided"];
    public static string Title(this Group g) => Titles[(int)g];
    /// Groups whose suggestions are routine enough to agree with in one step. A lead is always decided alone.
    public static bool Confirmable(this Group g) => g is Group.Published or Group.NotAncient;
}

public sealed class Candidate
{
    public required string Id { get; init; }
    public string Name { get; init; } = "";
    public string Status { get; init; } = "";
    public string Flagged { get; init; } = "";
    public string FlaggedBy { get; init; } = "";
    public string Tile { get; init; } = "";
    public IReadOnlyList<string> Evidence { get; init; } = [];
    public JsonObject Checks { get; init; } = [];
    public IReadOnlyList<Source> Sources { get; init; } = [];
    public IReadOnlyList<string> Decisions { get; init; } = [];
    public string Folder { get; init; } = "";
    /// The agent's suggested decision and its reason, if it left one.
    public Likely? Suggestion { get; set; }
    /// A measured rise a person asked to decide, though it would be kept on the map.
    public bool Raised { get; set; }
    /// A measured rise kept on the map rather than put to a person (ProjectStore.layer).
    public bool InLayer { get; set; }
    public double X { get; set; } = 0.5;
    public double Y { get; set; } = 0.5;
    /// What happened to a lead after it was marked worth reporting: sent, answered, visited (OPEN_LOOP O9).
    public IReadOnlyList<Progress> Progress { get; set; } = [];

    public static readonly IReadOnlyDictionary<string, string> ProgressWords = new Dictionary<string, string>
    {
        ["sent"] = "Sent to the records office", ["answered_known"] = "Answered: already on their record",
        ["answered_new"] = "Answered: recorded by them as new", ["visited"] = "Visited",
    };

    /// The find's tile with it ringed: a JPEG for new finds, a PNG in projects from before.
    public string Relief
    {
        get
        {
            string jpg = $"{Folder}/img/{Id}-relief.jpg", png = $"{Folder}/img/{Id}-relief.png";
            if (File.Exists(jpg)) return jpg;
            if (Tile.Length == 0 || File.Exists(png)) return png;
            // A find not checked yet has no relief of its own (Decide showed "None yet" for thousands of measured rises);
            // its tile's picture, drawn when the ground was cut, is the same whole tile.
            var whole = Path.GetDirectoryName(Folder.TrimEnd('/', '\\')) + $"/data/tiles/{Tile}-composite.png";
            return File.Exists(whole) ? whole : png;
        }
    }
    public string Section => $"{Folder}/img/{Id}-section.png";
    /// The same slice north to south (check_finds cuts both).
    public string SectionNS => $"{Folder}/img/{Id}-section-ns.png";
    public string FilePath => $"{Folder}/{Id}.md";

    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>
    {
        ["flagged"] = "Not yet checked",
        ["ground_confirmed"] = "In the ground",
        ["modern"] = "Modern feature",
        ["natural"] = "Natural feature",
        ["already_published"] = "Already published",
        ["no_match_in_sources_read"] = "No match in the sources read",
        ["reported"] = "Reported to the heritage authority",
    };

    /// A flag with its section and its modern-features check on record is waiting for the person, not for more checks.
    public string StatusLabel
    {
        get
        {
            if (Waiting && Likely is { } s && Labels.TryGetValue(s.Status, out var label)) return "Suggested: " + label.ToLowerInvariant();
            if (Status == "flagged" && Checks.ContainsKey("section") && Checks.ContainsKey("modern")) return "Needs your decision";
            return Labels.GetValueOrDefault(Status, Status);
        }
    }

    /// One height, named for what it measures, as ledger.height_words says it: from the shape check, or from the slice
    /// (above the line between its ends) only when there is no shape check.
    public static string HeightWords(JsonObject checks)
    {
        JsonNode? shape = checks.Obj("shape"), sec = checks.Obj("section");
        if (shape.Num("rise_m") is { } rise)
        {
            if (shape.Num("sink_m") is { } sink && sink > Math.Max(0.2, rise)) return $"{Words.Number(sink)} m below the ground around it";
            return $"rises {Words.Number(rise)} m above the ground around it";
        }
        if (sec.Num("feature_height_m") is { } h) return $"{Words.Number(h)} m above the line between the slice's ends";
        return "height not measured";
    }

    /// Still waiting for a person's decision.
    public bool Waiting => Status is "flagged" or "ground_confirmed";

    /// What likely and group come to, worked out once when the project is read: in a large project they are asked
    /// tens of thousands of times a redraw, and likely searches the sources' words.
    (Likely? likely, Group group, int agreement)? settled;
    public void Settle()
    {
        settled = null;
        var l = FindLikely();
        settled = (l, FindGroup(l), CountAgreement());
    }

    /// What the find probably is: the agent's suggestion, or else a read source whose finding names it, or the map check.
    public Likely? Likely => settled is { } s ? s.likely : FindLikely();

    Likely? FindLikely()
    {
        if (Suggestion is { } s) return s;
        var word = new Regex($@"\b{Regex.Escape(Id)}\b");
        if (Sources.FirstOrDefault(x => x.Status == "read" && word.IsMatch(x.Finding)) is { } named)
            return new("already_published", named.Title, "the sources on its record");
        var modern = Checks.Obj("modern");
        if (modern.Bool("likely_modern") == true && Sources.All(x => x.Status != "read")
            && modern.Str("summary") is { } summary && !summary.Contains("historic places mapped"))
        {
            // Roads and buildings beside a mapped historic place say nothing either way, so the map alone suggests nothing there.
            return new("modern", summary, "the map check");
        }
        return null;
    }

    /// How many of three independent checks point to something built: the shape check (a coherent, round rise, or a
    /// hollow with nothing against it), a model's eye (the agent or the bulk look marked it and the agent does not call
    /// it natural or modern) and the second model. A ranks for three, B for two, C for one or none. It orders finds;
    /// it never decides which ones wait for a person.
    public int Agreement => settled?.agreement ?? CountAgreement();

    int CountAgreement()
    {
        var hints = Checks.Obj("shape").Strs("hints");
        var shapeSays = (hints.Count == 1 && hints[0] == "a coherent, round rise") || (hints.Count == 1 && hints[0].StartsWith("a hollow"));
        var eyeSays = !FlaggedBy.StartsWith("measured") && Likely?.Status is not ("natural" or "modern");
        return new[] { shapeSays, eyeSays, SecondSaysBuilt == true }.Count(x => x);
    }
    public string Rank => Agreement >= 3 ? "A" : Agreement == 2 ? "B" : "C";

    /// Whether the second model called it built (null when there is no second opinion yet).
    public bool? SecondSaysBuilt => Checks.Obj("second_look").Bool("agrees");

    /// Leads first, then the finds where the agent and the second model disagree, then the routine ones. A find the agent
    /// calls natural that the second model calls built is a disagreement; a modern find is built, so "built" agrees with it.
    public Group Group => settled?.group ?? FindGroup(Likely);

    Group FindGroup(Likely? likely)
    {
        if (!Waiting) return Group.Decided;
        if (InLayer) return Group.Layer;
        return likely?.Status switch
        {
            "already_published" => Group.Published,
            "natural" => SecondSaysBuilt == true ? Group.LookAgain : Group.NotAncient,
            "modern" => Group.NotAncient,
            "no_match_in_sources_read" => Group.Closer,
            _ => Group.Open,
        };
    }

    /// The name of the Theme colour that goes with the status.
    public string StatusColor => Status switch
    {
        "flagged" => "amber",
        "ground_confirmed" or "no_match_in_sources_read" or "reported" => "accent",
        "already_published" => "tan",
        _ => "faint",
    };

    public string FlaggedOn => DateTime.TryParseExact(Flagged, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        ? Words.Day(date) : Flagged;
}

public sealed class RunStatus
{
    public int Tiles, Unscreened, Screened, Unreadable;
    public int Candidates;
    public int Controls, ControlsFound;
    public List<string> NeedsPerson = [];

    public int Readable => Tiles - Unreadable;
    public double Progress => Readable > 0 ? (double)Screened / Readable : 0;
}

public sealed record PlanStep(string Text, string Status);

public sealed class ChatItem
{
    public enum Kinds { User, Agent, Step, Plan, Note }
    public enum States { Running, Done, Failed }

    public required string Id { get; init; }
    public Kinds Kind { get; set; }
    public string Text { get; set; } = "";
    public string Icon { get; set; } = "circle";
    public States State { get; set; } = States.Done;
    public string? Tool { get; set; }
    public List<string> Details { get; set; } = [];
    public string? Result { get; set; }
    public List<string> Images { get; set; } = [];
    public bool ShowsImage { get; set; }
    public List<PlanStep> Plan { get; set; } = [];
    public string? ProjectPath { get; set; }
    public List<string> Files { get; set; } = [];
    /// The engine's turn this belongs to, so a chat can be copied up to here.
    public string? Turn { get; set; }
}

/// Something attached to a message: an image, a sound, a video, or any other file.
public sealed record Attachment(string Path)
{
    public enum Kinds { Image, Audio, Video, File }
    public string Id => Path;
    public string Name => System.IO.Path.GetFileName(Path);

    static readonly HashSet<string> Images = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".tif", ".tiff", ".heic" };
    static readonly HashSet<string> Videos = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".m4v", ".avi", ".mkv", ".webm", ".wmv" };
    static readonly HashSet<string> Sounds = new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".m4a", ".aac", ".flac", ".ogg", ".wma", ".aiff" };

    public Kinds Kind
    {
        get
        {
            var ending = System.IO.Path.GetExtension(Path);
            return Images.Contains(ending) ? Kinds.Image : Videos.Contains(ending) ? Kinds.Video : Sounds.Contains(ending) ? Kinds.Audio : Kinds.File;
        }
    }

    public string Icon => Kind switch { Kinds.Image => "photo", Kinds.Audio => "waveform", Kinds.Video => "film", _ => "doc" };
}

/// An open lidar survey from a public catalog.
public sealed record Survey(string Id, string Title, string Collected, string Why, string Url, IReadOnlyList<double> Box, IReadOnlyList<double> Start);

/// A place to begin: a known site to learn on, or an area where searching is still useful.
public sealed record StartingPoint(string Id, StartingPoint.Kinds Kind, string Title, string Place, string About, string Source, string Name, string Question,
                                   IReadOnlyList<string> Box)
{
    public enum Kinds { Learn, Search, Own, Chat }

    public string? Dataset { get; init; }
    /// Where the New project map opens when no area is set yet, as latitude, longitude and span in degrees.
    public IReadOnlyList<double>? Look { get; init; }
    /// A place name to look up when the New project page opens, for a project started from typed text.
    public string? Search { get; init; }
    /// The general chat this project is made from. It moves into the project once the project exists.
    public string? Chat { get; init; }
    /// Why this area, as the chat settled it.
    public string? WhyHere { get; init; }
    /// What the chat read and ruled out, and the chat itself in plain words: the project's first records.
    public IReadOnlyList<string> Sources { get; init; } = [];
    public IReadOnlyList<string> RuledOut { get; init; } = [];
    public string? Conversation { get; init; }
    /// Make the project in the person's GitHub folder rather than the Dighouse folder. Only ever set because they asked.
    public bool InGitHub { get; init; }
    /// Run the whole search once the project is made, because the person asked for a search.
    public bool SearchNow { get; init; }

    public (double lat, double lon)? Centre
    {
        get
        {
            var n = Box.Select(b => double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : (double?)null).OfType<double>().ToList();
            return n.Count == 4 ? ((n[1] + n[3]) / 2, (n[0] + n[2]) / 2) : null;
        }
    }
}

/// A project the agent offered from a general chat (suggest_project): what the New project page is filled in with.
public sealed class ProjectOffer
{
    public string Name = "", Question = "", Purpose = "", Feasibility = "", WhyHere = "", Place = "", Folder = "";
    public List<double>? Box;
    public List<string> Sources = [], RuledOut = [];
    public bool InGitHub, SearchNow;

    /// From the tool's reply.
    public static ProjectOffer? From(string? reply)
    {
        var info = Json.ParseObject(reply);
        if (info.Bool("offered") != true || info.Str("name") is not { } name || info.Str("question") is not { } question) return null;
        var box = (info.At("box") as JsonArray)?.Select(n => n.Num()).OfType<double>().ToList();
        return new ProjectOffer
        {
            Name = name, Question = question, Purpose = info.Str("purpose") ?? "", Feasibility = info.Str("feasibility") ?? "",
            WhyHere = info.Str("why_here") ?? "", Place = info.Str("place") ?? "", Box = box is { Count: 4 } ? box : null,
            Sources = info.Strs("sources"), RuledOut = info.Strs("ruled_out"), InGitHub = info.Bool("work_in_github") ?? false,
            Folder = info.Str("folder") ?? "", SearchNow = info.Bool("search_now") ?? false,
        };
    }

    /// A chat in plain words for the project's notes: what the person said, what the agent answered, and each step.
    public static string Conversation(IEnumerable<ChatItem> items)
    {
        var lines = items.Select(item => item.Kind switch
        {
            ChatItem.Kinds.User => "**Person:** " + item.Text,
            ChatItem.Kinds.Agent => item.Text.Length == 0 ? null : "**Agent:** " + item.Text,
            ChatItem.Kinds.Step => item.Tool == "thinking" ? null : "- " + item.Text,
            _ => null,
        }).OfType<string>();
        var all = string.Join("\n\n", lines);
        return all.Length > 40_000 ? all[..40_000] : all;
    }
}

/// A tool server the person added to Dighouse.
public sealed record ToolServer([property: JsonPropertyName("name")] string Name, [property: JsonPropertyName("command")] string Command)
{
    [JsonIgnore] public string Id => Name;
    [JsonIgnore] public string Key => string.Concat(Name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_'));
}

/// How numbers and dates read in a sentence, as Swift's formatted() writes them on the Mac.
public static class Words
{
    /// 2 for 2.0, 1.5 for 1.5, and no more than six decimal places.
    public static string Number(double x) => x.ToString("#,0.######", CultureInfo.CurrentCulture);

    /// A number as the tools and the records write one, whatever the system's language.
    public static string Plain(double x) => x.ToString("R", CultureInfo.InvariantCulture);

    /// "Nov 21, 2026".
    public static string Day(DateTime date) => date.ToString("MMM d, yyyy", CultureInfo.CurrentCulture);

    /// "roads, buildings, and paths", as the Mac's ListFormatter joins a list in English.
    public static string List(IReadOnlyList<string> items) => items.Count switch
    {
        0 => "", 1 => items[0], 2 => $"{items[0]} and {items[1]}", _ => string.Join(", ", items.Take(items.Count - 1)) + ", and " + items[^1],
    };
}
