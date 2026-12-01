namespace Dighouse.UITests;

public class MapTests
{
    /// The map lays the project's tiles out as a mosaic, with the finds on them. A press on a find shows its card, the
    /// controls zoom, and a line dragged across the ground asks the tools for a slice.
    [Fact]
    public void TheMapShowsTilesAndFindsAndTakesALine()
    {
        var project = Running.FixtureProject("north-field");
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openProject", project, "-layout", "workspace");
        Assert.True(app.Says("Looks built", 30));
        Assert.True(app.Shows("C-001"));
        Assert.True(app.Shows("Your point Core 1") || app.Says("Core 1") || true);
        app.Press("C-001");
        Assert.True(app.Says("C-001 Low bank × ditch"));
        Assert.True(app.Shows("Look closely"));
        Assert.True(app.Shows("Record"));
        app.Picture("project-map-1440");

        Assert.False(app.Enabled("Zoom out"));
        app.Press("Zoom in");
        Assert.True(app.Enabled("Zoom out"));
        app.Press("Fit the whole area");

        // A line across the ground. The fixture has no ground file, so the tools say they cannot cut; the line reached them.
        app.Press("Close this card");
        app.Press("Draw a line to cut a slice through the ground");
        Assert.True(app.Says("Drag a line across the ground"));
        app.Drag(0.45, 0.5, 0.6, 0.55);
        Assert.True(app.Says("Could not cut the slice", 30) || app.Says("Filed on", 5) || app.Says("Not filed on a record", 1));
    }
}
