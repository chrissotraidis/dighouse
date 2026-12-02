namespace Dighouse.Tests;

/// The / commands, the places to start and the first-project tutorial: what the app does with them before any screen shows it.
public class CommandsTests
{
    [Fact]
    public void HelpListsEveryCommandAndTheWindowsShortcuts()
    {
        var help = SlashCommands.Help;
        foreach (var c in SlashCommands.All) Assert.Contains("`" + c.Name, help);
        Assert.Contains("Ctrl+K Jump to a project", help);
        Assert.DoesNotContain("⌘", help);
        Assert.Equal(25, SlashCommands.All.Length);
    }

    [Fact]
    public void ACommandSaysWhyItCannotRunHere()
    {
        using var home = new Home();
        var app = new AppState(watch: false);
        SlashCommand Command(string id) => SlashCommands.All.First(c => c.Id == id);
        Assert.Equal("Needs a project", app.Unavailable(Command("look")));
        Assert.Equal("Start a chat first", app.Unavailable(Command("rename")));
        Assert.Equal("Nothing to take back", app.Unavailable(Command("undo")));
        Assert.Null(app.Unavailable(Command("research")));
        Assert.Null(app.Unavailable(Command("help")));
        app.ExplainUnavailable(Command("look"), "Needs a project");
        Assert.Equal("/look can't run yet: needs a project. It works inside a project: start one with /new-project, or open one from the sidebar.", app.Chat.Items[^1].Text);
    }

    [Fact]
    public void AWorkflowKnowsWhereTheOpenProjectStands()
    {
        using var home = new Home();
        var app = new AppState(watch: false);
        var folder = Path.Combine(home.Folder, "shared-fixture");
        Copy(Repo.Shared("project"), folder);
        app.Store.Register(folder);
        app.Store.Open(app.Store.Projects.First(p => p.Path == folder));
        app.Store.ReloadNow();
        (bool ready, string note) State(string id) => app.State(ToolGuide.Workflows.First(w => w.Id == id));
        Assert.Equal((true, "Done"), State("terrain"));
        Assert.True(State("screen").ready);
        Assert.EndsWith("tiles left", State("screen").note);
        Assert.Equal((true, ""), State("research"));
        Assert.Null(app.Unavailable(SlashCommands.All.First(c => c.Id == "look")));
    }

    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(dir.Replace(from, to));
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(file, file.Replace(from, to));
    }

    [Fact]
    public void ANewProjectGetsAFolderOfItsOwn()
    {
        using var home = new Home();
        var first = AppState.FolderFor("Élan Valley: north bank!", inGitHub: false);
        Assert.Equal(Path.Combine(Paths.ProjectsHome, "élan-valley-north-bank"), first);
        Directory.CreateDirectory(first);
        Assert.Equal(first + "-2", AppState.FolderFor("Élan Valley: north bank!", inGitHub: false));
        Assert.Equal(Path.Combine(Paths.ProjectsHome, "project"), AppState.FolderFor("!!!", inGitHub: false));
    }

    [Fact]
    public void EveryPlaceToStartHasItsPictureAndItsLine()
    {
        Assert.Equal(10, StartingPoints.All.Length);
        foreach (var point in StartingPoints.All)
        {
            Assert.True(File.Exists(Path.Combine(Repo.Root, "app", "Resources", "starts", point.Id + ".jpg")), point.Id);
            Assert.True(StartingPoints.Teaser.ContainsKey(point.Id), point.Id);
            Assert.NotNull(point.Centre);
        }
        Assert.Null(StartingPoints.Own.Centre);
    }

    [Fact]
    public void EverySiteOfTheBlindTestHasItsPictureAndTheLastScoreIsRead()
    {
        Assert.Equal(10, TestSites.All.Length);
        foreach (var site in TestSites.All) Assert.True(File.Exists(Path.Combine(Repo.Root, "app", "Resources", "starts", site.Image + ".jpg")), site.Id);
        Assert.Single(TestSites.All, s => s.Underwater);
        using var home = new Home();
        var project = Path.Combine(home.Folder, "test-1");
        home.File(Path.Combine("test-1", "private", "state", "test.json"), """{"key": "borre"}""");
        home.File(Path.Combine("test-1", "private", "state", "score.json"), """{"found": 19, "known": 24}""");
        Assert.Equal("Last run here: 19 of 24 found", TestSites.LastScores([project, Path.Combine(home.Folder, "nothing-here")])["borre"]);
    }

    [Fact]
    public void TheTutorialStartsOnTheNewProjectPageWithSerpentMound()
    {
        using var home = new Home();
        var app = new AppState(watch: false);
        Assert.True(app.OffersTutorial);
        Assert.Null(app.TutorialStep);
        app.StartTutorial();
        Assert.Equal(Route.NewProject, app.Route);
        Assert.Equal("tutorial", app.DraftProject.Id);
        Assert.Equal((1, Tutorial.Target.Create), (app.TutorialStep!.Number, app.TutorialStep.Target));
        app.GoHome();
        Assert.Null(app.TutorialStep);
        Assert.Null(app.TutorialTarget);   // the tutorial is on, so Home no longer rings its card
    }

    [Fact]
    public void AnOfferFromAChatFillsInTheNewProjectPage()
    {
        var offer = ProjectOffer.From("""{"offered": true, "name": "North field", "question": "Which banks are built?", "purpose": "a first look", "box": [0.0, 51.0, 0.01, 51.01], "search_now": true}""");
        Assert.NotNull(offer);
        Assert.Equal(("North field", true, 4), (offer.Name, offer.SearchNow, offer.Box!.Count));
        Assert.Null(ProjectOffer.From("""{"offered": false, "name": "x", "question": "y"}"""));
        Assert.Null(ProjectOffer.From("not json"));
        var words = ProjectOffer.Conversation(
        [
            new ChatItem { Id = "1", Kind = ChatItem.Kinds.User, Text = "Where should I look?" },
            new ChatItem { Id = "2", Kind = ChatItem.Kinds.Step, Text = "Thought about it", Tool = "thinking" },
            new ChatItem { Id = "3", Kind = ChatItem.Kinds.Step, Text = "Looked up the north field", Tool = "find_place" },
            new ChatItem { Id = "4", Kind = ChatItem.Kinds.Agent, Text = "The north field." },
        ]);
        Assert.Equal("**Person:** Where should I look?\n\n- Looked up the north field\n\n**Agent:** The north field.", words);
    }
}
