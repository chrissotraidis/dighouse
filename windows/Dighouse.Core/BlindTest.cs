namespace Dighouse;

public sealed partial class AppState
{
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
