using System.Text.Json.Nodes;

namespace Dighouse.Tests;

public class ProjectStoreTests
{
    static readonly string Project = Repo.Shared("project");

    /// What the app makes of a project folder, in the words of project.expected.json. The Swift tests build the same.
    static JsonObject Made(string root)
    {
        var records = ProjectStore.Look(root).records;
        var s = ProjectStore.Read(root, records);
        var g = ProjectStore.GlanceAt(root);
        static JsonArray List(IEnumerable<string> values) => new(values.Select(v => (JsonNode)v).ToArray());
        return new JsonObject
        {
            ["terrains"] = new JsonArray(s.Terrains.Select(t => (JsonNode)new JsonObject
            {
                ["id"] = t.Id, ["name"] = t.Name, ["is_own"] = t.IsOwn, ["area"] = t.Area, ["res"] = t.Res, ["area_km2"] = t.AreaKm2,
            }).ToArray()),
            ["tiles"] = new JsonArray(s.Tiles.Select(t => (JsonNode)new JsonObject
            {
                ["id"] = t.Id, ["short"] = t.Short, ["terrain"] = t.Terrain, ["row"] = t.Row, ["col"] = t.Col, ["rows"] = t.Rows, ["cols"] = t.Cols,
                ["status"] = t.Status, ["verdict"] = t.Verdict,
            }).ToArray()),
            ["finds"] = new JsonArray(s.Candidates.Select(c => (JsonNode)new JsonObject
            {
                ["id"] = c.Id, ["name"] = c.Name, ["status"] = c.Status, ["label"] = c.StatusLabel, ["group"] = c.Group.Title(), ["rank"] = c.Rank,
                ["agreement"] = c.Agreement, ["in_layer"] = c.InLayer, ["waiting"] = c.Waiting, ["raised"] = c.Raised, ["likely"] = c.Likely?.Status,
                ["likely_by"] = c.Likely?.By, ["second_says_built"] = c.SecondSaysBuilt, ["height"] = Candidate.HeightWords(c.Checks),
                ["x"] = c.X, ["y"] = c.Y, ["flagged_by"] = c.FlaggedBy, ["sources"] = List(c.Sources.Select(x => x.Title)),
                ["links"] = List(c.Sources.Select(x => x.Link)), ["decisions"] = List(c.Decisions.Select(d => d[(d.IndexOf(" · ") + 3)..])),
            }).ToArray()),
            ["needs_you"] = List(s.Groups.NeedsYou.Select(c => c.Id)),
            ["to_agree"] = List(s.Groups.ToAgree.Select(c => c.Id)),
            ["on_map"] = s.Groups.OnMap,
            ["kept_on_the_map"] = List(s.Candidates.Where(c => c.InLayer).Select(c => c.Id)),
            ["worth_asking"] = List(ProjectStore.WorthAsking(s.Candidates)),
            ["tally"] = new JsonObject
            {
                ["open"] = s.Tally.Open, ["to_check"] = s.Tally.ToCheck, ["to_ask"] = s.Tally.ToAsk, ["to_search"] = s.Tally.ToSearch, ["unprepared"] = s.Tally.Unprepared,
                ["report_ready"] = s.Tally.ReportReady, ["checked"] = s.Tally.Checked, ["seconded"] = s.Tally.Seconded, ["sourced"] = s.Tally.Sourced,
            },
            ["all_sources"] = List(s.AllSources.Select(x => x.Title)),
            ["project_sources"] = new JsonArray(s.Sources.Select(x => (JsonNode)new JsonObject
            {
                ["title"] = x.Title, ["status"] = x.Status, ["status_label"] = x.StatusLabel, ["finding"] = x.Finding, ["link"] = x.Link, ["host"] = x.Host,
            }).ToArray()),
            ["points"] = new JsonArray(s.Points.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["tile"] = x.Tile, ["x"] = x.X, ["y"] = x.Y }).ToArray()),
            ["blind_test"] = s.BlindTest,
            ["glance"] = new JsonObject
            {
                ["tiles"] = g.Tiles, ["unscreened"] = g.Unscreened, ["finds"] = g.Finds, ["undecided"] = g.Undecided, ["needs_you"] = g.NeedsYou, ["to_agree"] = g.ToAgree,
                ["leads"] = new JsonArray(g.Leads.Select(l => (JsonNode)new JsonObject { ["id"] = l.Id, ["name"] = l.Name, ["agreement"] = l.Agreement, ["rank"] = l.Rank, ["x"] = l.X, ["y"] = l.Y }).ToArray()),
            },
            ["searched_boxes"] = ProjectStore.SearchedBoxes([root]).Count,
        };
    }

    [Fact]
    public void AProjectIsReadAsOnTheMac()
    {
        var made = Made(Project);
        var file = Repo.Shared("project.expected.json");
        if (Environment.GetEnvironmentVariable("DIGHOUSE_WRITE_EXPECTED") == "1")
        {
            made.Insert(0, "about", "What each app must make of tests/fixtures/shared/project: its ground, tiles and finds, how the finds are sorted for a person, and the counts the pages show. Written from the Windows app's reading (DIGHOUSE_WRITE_EXPECTED=1 dotnet test) and checked by eye; the Swift tests must give the same.");
            File.WriteAllText(file, made.ToJsonString(Json.Indented).Replace("\r\n", "\n") + "\n");
        }
        var expected = Json.ParseObject(File.ReadAllText(file))!;
        expected.Remove("about");
        Assert.Equal(expected.ToJsonString(Json.Indented), made.ToJsonString(Json.Indented));
    }

    [Fact]
    public void TheAppAgreesWithTheToolsOnWhatIsKeptOnTheMap()
    {
        var tools = Json.ParseObject(File.ReadAllText(Repo.Shared("project.tools.json")))!;
        var s = ProjectStore.Read(Project, ProjectStore.Look(Project).records);
        Assert.Equal(tools.Strs("finds"), s.Candidates.Select(c => c.Id));
        Assert.Equal(tools.Strs("kept_on_the_map"), s.Candidates.Where(c => c.InLayer).Select(c => c.Id).Order());
        foreach (var c in s.Candidates)
        {
            Assert.Equal(tools.Obj("statuses").Str(c.Id), c.Status);
            Assert.Equal(tools.Obj("height_words").Str(c.Id), Candidate.HeightWords(c.Checks));   // the app and the record say one height
        }
    }

    [Fact]
    public void ProjectsAreListedOpenedAndRemoved()
    {
        using var home = new Home();
        var root = Path.Combine(Paths.ProjectsHome, "shared-fixture");
        Copy(Project, root);
        var store = new ProjectStore(watch: false);
        Assert.Empty(store.Projects);
        store.Register(root);
        store.Register(root);   // listed once
        var listed = Assert.Single(store.Projects);
        Assert.Equal("Shared fixture", listed.Name);
        Assert.Equal(root, Settings.Shared.Decode<List<ProjectRef>>("projects")!.Single().Path);

        store.Open(listed);
        Assert.Equal(9, store.Candidates.Count);
        Assert.Equal(4, store.Tiles.Count);
        Assert.Equal("Low bank × ditch", store.Candidate("C-001")!.Name);
        Assert.Null(store.Candidate("C-999"));
        Assert.Equal("5 need you · 2 to agree with", store.DecideWords);
        Assert.Equal(2, store.DecideMinutes);
        Assert.Equal(2, store.AreaCount);
        Assert.Equal(250, store.TileMetres(store.Candidate("C-001")!));
        Assert.Equal(0.24, store.CloseSide(store.Candidate("C-001")!));
        Assert.Equal((4, 1, 1, 2, 9), (store.Status.Tiles, store.Status.Unscreened, store.Status.Unreadable, store.Status.Screened, store.Status.Candidates));
        Assert.Equal(["C-001", "C-003", "C-005"], store.Strongest(3, store.NeedsYou).Select(c => c.Id));   // equals: the oldest first
        Assert.Equal(root, Settings.Shared.String("currentProject"));
        Assert.Contains(Mentions.Pool(store), m => m.Kind == Mention.Kinds.Candidate && m.Label == "C-001");
        Assert.Contains(Mentions.Pool(store), m => m.Kind == Mention.Kinds.File && m.Label == "notes/INDEX.md");
        Assert.DoesNotContain(Mentions.Pool(store), m => m.Label.StartsWith("private"));

        // The next launch lists it and opens it again. A project renamed while the app was closed shows its new name.
        var state = Path.Combine(root, "private", "state", "project.json");
        File.WriteAllText(state, File.ReadAllText(state).Replace("\"Shared fixture\"", "\"North field\""));
        var next = new ProjectStore(watch: false);
        Assert.Equal("North field", next.Current?.Name);
        Assert.Equal(9, next.Candidates.Count);

        next.Remove(next.Current!);
        Assert.Empty(next.Projects);
        Assert.Null(next.Current);
        Assert.Empty(next.Candidates);
        next.AdoptNew();   // a project taken off the list stays off it
        Assert.Empty(next.Projects);
        Assert.True(Directory.Exists(root));   // removing from the list deletes nothing
    }

    [Fact]
    public void AProjectMadeOutsideTheAppJoinsTheList()
    {
        using var home = new Home();
        var store = new ProjectStore(watch: false);   // notes when it first looked
        Thread.Sleep(50);
        Copy(Project, Path.Combine(Paths.ProjectsHome, "made-elsewhere"));
        Directory.CreateDirectory(Path.Combine(Paths.ProjectsHome, "not-a-project"));
        store.AdoptNew();
        Assert.Equal("Shared fixture", Assert.Single(store.Projects).Name);
    }

    [Fact]
    public void TheRunStatusIsReadFromTheToolsReply()
    {
        var status = ProjectStore.StatusFrom("""{"coverage": {"tiles": 12, "unscreened": 3, "screened": 8, "unreadable": 1}, "candidates": {"flagged": 4, "modern": 1}, "controls": {"registered": 2, "found_again": 1}, "needs_a_person": ["C-001"]}""")!;
        Assert.Equal((12, 3, 8, 1, 5, 2, 1), (status.Tiles, status.Unscreened, status.Screened, status.Unreadable, status.Candidates, status.Controls, status.ControlsFound));
        Assert.Equal(11, status.Readable);
        Assert.Equal(8.0 / 11, status.Progress);
        Assert.Equal(["C-001"], status.NeedsPerson);
        Assert.Null(ProjectStore.StatusFrom("not json"));
    }

    static void Copy(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
