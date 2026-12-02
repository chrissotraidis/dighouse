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
        Assert.True(app.Says("Click the map to place the area first."));
        app.Press("Edges in degrees");
        Assert.True(app.Shows("West"));
        app.Type("West", "0.0"); app.Type("South", "51.0"); app.Type("East", "0.01"); app.Type("North", "51.01");
        Assert.True(app.Says("Give the project a name."));
        app.Type("Project name", "North field");
        Assert.True(app.Enabled("Create project"));
    }

    /// The map: a click on the gold of open lidar goes to that region, a second click places the area there, the open
    /// data that covers it is listed, and Create makes the project.
    [Fact]
    public void AnAreaChosenOnTheMapMakesAProject()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openPage", "new");
        Assert.True(app.Says("The gold areas have open lidar. Click one to go there.", 30));
        Thread.Sleep(3000);   // the tiles and the shading arrive
        app.Picture("new-project-map-1440");
        // The United States, on the world as the map first shows it. A click before the map is ready to take one is
        // lost, so it is given again.
        for (var tries = 0; tries < 3; tries++)
        {
            app.Drag(0.538, 0.528, 0.538, 0.528);
            if (app.Says("Open lidar: United States", 8)) break;
        }
        Assert.True(app.Says("Open lidar: United States", 1));
        Thread.Sleep(1500);
        app.Drag(0.73, 0.43, 0.73, 0.43);
        Assert.True(app.Says("Click the map to move the search area", 20));
        Assert.True(app.Says("USGS 3DEP", 90));   // what covers it, from the tools' live catalogs
        app.Type("Project name", "Picked on the map");
        Thread.Sleep(2000);
        app.Picture("new-project-area-1440");
        app.Press("Create project");
        Assert.True(app.Shows("Records", 60));
        Assert.True(File.Exists(Path.Combine(app.Home, "Dighouse", "picked-on-the-map", "PROJECT.md")));
    }
}
