namespace Dighouse.UITests;

public class ToolboxTests
{
    /// The Toolbox: a step of the open project runs from its card, the open data shows on a map with a page for each
    /// service, and the walk through one real search steps to its slice.
    [Fact]
    public void TheToolboxRunsAStepAndShowsWhatItReadsAndHowASearchWorks()
    {
        var project = Running.FixtureProject("north-field");
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openProject", project, "-openPage", "toolbox");
        Assert.True(app.Says("Start a search or any step of one", 30));
        Assert.True(app.Shows("Run Get the ground"));
        app.Picture("toolbox-1440");

        app.Press("What it can read");
        Assert.True(app.Says("All of it is public and needs no account."));
        app.Press("Zoom in. The scroll wheel zooms toward the pointer.");
        app.Picture("toolbox-data-1440");
        app.Press("USGS 3DEP, United States");
        Assert.True(app.Says("Public-domain lidar of most of the United States."));
        Assert.True(app.Shows("Ask the agent…"));
        app.Picture("toolbox-source-1440");
        app.Press("All open data");

        app.Press("How a search works");
        app.Press("4. Check");
        app.Picture("toolbox-how-1440");
        Assert.True(app.Says("Drag across the mound to cut a slice."));
        Assert.True(app.Says("The ground rises"));
        app.Press("Second opinion");
        Assert.True(app.Says("A different model agrees"));

        // Last, because a run that ends with finds lacking suggestions asks for them in the chat, as on the Mac.
        app.Press("Do something");
        app.Press("Run Get the ground");
        Assert.True(app.Says("Looked up Poverty Point", 30));
    }
}
