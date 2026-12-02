using System.Text.Json.Nodes;

namespace Dighouse;

/// Blind tests on known sites: the sites a newcomer can try. The list itself is copied from BlindTest.swift.
public static partial class TestSites
{
    /// Tests: what kind of feature the site tests, in a few words.
    public sealed record Site(string Id, string Title, string Place, string About, string Image, string Tests = "", bool Underwater = false);

    /// The last score on each site, from the blind tests on this PC: "19 of 19 found".
    public static Dictionary<string, string> LastScores(IEnumerable<string> paths)
    {
        var newest = new Dictionary<string, (double when, string words)>();
        foreach (var path in paths)
        {
            static JsonObject? Read(string file)
            {
                try { return Json.ParseObject(File.ReadAllText(file)); } catch (IOException) { return null; }
            }
            var scoreFile = Path.Combine(path, "private", "state", "score.json");
            if (Read(Path.Combine(path, "private", "state", "test.json")).Str("key") is not { } key || Read(scoreFile) is not { } score
                || score.Int("found") is not { } found || score.Int("known") is not { } known) continue;
            var when = ProjectStore.Modified(scoreFile) ?? 0;
            if (!newest.TryGetValue(key, out var had) || had.when < when) newest[key] = (when, $"Last run here: {found} of {known} found");
        }
        return newest.ToDictionary(pair => pair.Key, pair => pair.Value.words);
    }
}

public sealed partial class AppState
{
    /// Start a blind test: the tools make a project whose name says nothing about the place, then the whole search runs.
    public void StartTest(TestSites.Site site)
    {
        if (PlaceBusy is not null || ToolGuide.Workflows.FirstOrDefault(w => w.Id == "full") is not { } flow) return;
        PlaceBusy = site.Title;
        PlaceProblem = null;
        TestPicking = false;
        _ = Start();

        async Task Start()
        {
            try
            {
                var reply = await Engine.CallTool("start_test", new JsonObject { ["folder"] = Paths.ProjectsHome, ["site"] = site.Id });
                if (Json.ParseObject(reply).Str("project") is not { } path)
                {
                    PlaceProblem = $"The test could not start: {(reply.Length > 200 ? reply[..200] : reply)}";
                    return;
                }
                Store.Register(path);
                if (Store.Projects.FirstOrDefault(p => p.Path == path) is { } project) Open(project);
                await Task.Delay(400);   // let the project's chat list open first
                Run(flow);
            }
            catch (EngineError error) { PlaceProblem = error.Message; }
            finally { PlaceBusy = null; }
        }
    }

    /// What is this? A quick look at a place in a general chat, with the cheap model's plain description.
    public void WhatIs(string place)
    {
        var name = place.Trim();
        if (name.Length == 0) return;
        if (Store.Current is not null) Store.Close();
        Chat.Draft = "";
        _ = Look();

        async Task Look()
        {
            await Chat.Open(null);
            Ask($"What is this? Call quick_look with place \"{name}\". Then, in a few short plain sentences: what the shapes in the two pictures probably are (built, natural or modern, and why), what is on open record nearby and from which sources, and what a full search could add. Never call anything new. Do not start a project.",
                $"What is {name}?");
        }
    }

    /// Search a quick look's square properly: a project there, and the whole search.
    public void SearchHere(string name, IReadOnlyList<double> box)
    {
        if (ToolGuide.Workflows.FirstOrDefault(w => w.Id == "full") is not { } flow) return;
        _ = Search();

        async Task Search()
        {
            try
            {
                await CreateProject(name, $"What built features show in the ground at {name}, and which of them are already published?", box, fetch: false);
                await Task.Delay(400);
                Run(flow);
            }
            catch (EngineError error) { PlaceProblem = error.Message; }
        }
    }
}
