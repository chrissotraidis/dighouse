namespace Dighouse.UITests;

public class LayoutTests
{
    /// The main screens in the smallest window people use, 1280 by 800: a project beside its map, Decide, the Toolbox,
    /// Settings, New project and Home's map of where open data reaches, each with its main parts on screen.
    [Fact]
    public void TheMainScreensFitIn1280By800()
    {
        var project = Running.FixtureProject("north-field");
        using var app = new Running(null, "-windowSize", "1280x800", "-onboarded", "YES", "-openProject", project);
        Assert.True(app.Says("What was found", 30));
        Assert.True(app.Shows("Records"));
        app.Picture("project-1280");
        app.Press("Decide the strongest 5");
        Assert.True(app.Shows("Needs you · 5"));
        Assert.True(app.Shows("Agree: worth reporting"));
        app.Picture("decide-1280");
        app.Press("Close Decide");
        Assert.True(app.Gone("Needs you · 5"));

        app.Press("Toolbox");
        Assert.True(app.Says("Start a search or any step of one", 30));
        app.Picture("toolbox-1280");

        app.Press("Settings");
        app.Press("How it looks");
        Assert.True(app.Says("A project opens as"));
        Assert.True(app.Shows("Workspace only"));
        app.Picture("settings-looks-1280");

        app.Press("New project");
        Assert.True(app.Says("A project is one question about one area."));
        Assert.True(app.Shows("Create project"));
        app.Picture("new-project-1280");

        app.Press("Home");
        app.Press("The map");
        Assert.True(app.Says("The United States"));
        app.ScrollTo("The United States");
        app.Picture("home-map-1280");
    }
}

