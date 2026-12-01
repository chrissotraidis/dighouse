namespace Dighouse.UITests;

public class NewProjectTests
{
    /// A place to start fills in the New project page; Create makes the project's folder through the tools and opens
    /// the project, with its chat beside its workspace.
    [Fact]
    public void APlaceToStartMakesAProject()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES");
        app.Press("Cahokia");
        Assert.True(app.Says("Starting from Cahokia. You can change anything below."));
        Assert.True(app.Says("Open data here"));
        Assert.True(app.Says("\\Dighouse\\cahokia, its own folder with its own history."));
        app.Picture("new-project-1440");
        app.Press("Create project");
        Assert.True(app.Shows("Records", 60));
        Assert.True(app.Shows("Notes"));
        Assert.True(File.Exists(Path.Combine(app.Home, "Dighouse", "cahokia", "PROJECT.md")));
        Assert.True(app.Says("No ground yet"));
    }

    /// The first-project tutorial opens New project on Serpent Mound with its bar and its ring, and moves to its
    /// second step once the project is made. Getting the ground is then the person's own press.
    [Fact]
    public void TheTutorialWalksToItsSecondStep()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES");
        app.Press("Start your first project");
        Assert.True(app.Says("First project · Step 1 of 6 · Choose the place"));
        Assert.True(app.Says("Starting from Serpent Mound."));
        app.Picture("tutorial-step-1-1440");
        app.Press("Create project");
        Assert.True(app.Says("First project · Step 2 of 6 · Get the ground", 60));
        Assert.True(app.Shows("Get the ground"));
        Assert.Contains("\"tutorialOn\": true", app.Settings);
        app.Picture("tutorial-step-2-1440");
        app.Press("Leave");
        Assert.True(app.Gone("Leave"));
    }

    /// Without a place, Create waits: the page says what is missing, and a place's name is looked up through the tools.
    [Fact]
    public void ANewProjectNeedsANameAndAnArea()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openPage", "new");
        Assert.True(app.Says("A project is one question about one area."));
        Assert.False(app.Enabled("Create project"));
        Assert.True(app.Says("Find a place, or type its edges, to place the area first."));
        app.Press("Edges in degrees");
        Assert.True(app.Shows("West"));
        app.Type("West", "0.0"); app.Type("South", "51.0"); app.Type("East", "0.01"); app.Type("North", "51.01");
        Assert.True(app.Says("Give the project a name."));
        app.Type("Project name", "North field");
        Assert.True(app.Enabled("Create project"));
    }
}
