using FlaUI.Core.WindowsAPI;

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
        app.Press("C-001");
        Assert.True(app.Says("C-001 Low bank × ditch"));
        Assert.True(app.Shows("Look closely"));
        Assert.True(app.Shows("Record"));
        app.Picture("project-map-1440");

        Assert.False(app.Enabled("Zoom out"));
        app.Press("Zoom in");
        Assert.True(app.Enabled("Zoom out"));
        app.Press("Fit the whole area");

        // A line across the ground beside the find. The fixture has no ground file, so the tools say they cannot cut:
        // the line reached them.
        app.Press("Close this card");
        app.Press("Draw a line to cut a slice through the ground");
        Assert.True(app.Says("Drag a line across the ground"));
        app.DragBeside("C-001", -30, 20, 60, 0);
        Assert.True(app.Says("Could not cut the slice", 30));

        // The Data tab says what ground the project holds and writes the finds out for mapping software.
        app.Press("Data");
        Assert.True(app.Says("2 areas · 0.8 sq km · 4 tiles"));
        Assert.True(app.Says("2 points · 1 on the ground"));
        Assert.True(app.Shows("Choose a CSV…"));
        app.Press("Export finds");
        Assert.True(app.Says("Saved 9 finds to", 30));
        Assert.True(File.Exists(Path.Combine(project, "private", "exports", "candidates.geojson")));
        app.Picture("project-data-1440");
    }

    /// With real ground (DIGHOUSE_TEST_GROUND names a project that has lidar and a point called Core 1): a slice is cut
    /// beside the person's own point, drawn at another stretch and opened large; a height is followed and typed; a spot
    /// is marked. Run on a PC that has such a project; elsewhere it is skipped.
    [Fact]
    public void WithRealGroundASliceAHeightAndAMark()
    {
        if (Environment.GetEnvironmentVariable("DIGHOUSE_TEST_GROUND") is not { Length: > 0 } project) return;
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openProject", project, "-layout", "workspace");
        Assert.True(app.Shows("Your point Core 1", 30));
        app.Picture("project-map-ground-1440");

        app.Press("Draw a line to cut a slice through the ground");
        app.DragBeside("Your point Core 1", -90, 0, 160, 0);
        Assert.True(app.Says("Your points by the line: Core 1", 40));
        Assert.True(app.Says("m above NAVD88 at the start"));
        app.Press("×5");
        Assert.True(app.Says("Heights are drawn 5 times taller than lengths.", 40));
        app.Picture("project-slice-1440");
        app.Press("Open the slice large");
        Assert.True(app.Shows("Done"));
        app.Picture("project-slice-large-1440");
        app.Press("Done");
        Assert.True(app.Shows("Show the picture and table"));
        app.Press("Close this card");

        app.Press("Follow a height: shade the ground below it, as an old lake level or a flood would reach");
        Assert.True(app.Says("Ground below", 40));
        app.Type("Type a height in metres", "30.5");
        app.Keys("Type a height in metres", VirtualKeyShort.ENTER);
        Assert.True(app.Says("Ground below 30.50 m above NAVD88 is shaded", 40));
        app.Picture("project-follow-height-1440");
        app.Press("Close this card");

        // A spot marked by hand becomes a find in the person's name, and the agent is asked for the checks that need a model.
        var before = Directory.GetFiles(Path.Combine(project, "candidates"), "C-*.md").Length;
        app.Press("Mark what you see: click a spot and it gets the usual checks, or drag a box and the agent looks closely at that area");
        app.DragBeside("Your point Core 1", 60, 40);
        Assert.True(app.Says("Mark a spot"));
        app.Type("A low round mound by the stream", "A made-up mark for a check of the Windows app");
        app.Picture("project-mark-1440");
        app.Press("Mark it and check");
        Assert.True(app.Says("Checks for C-", 120));
        Assert.Equal(before + 1, Directory.GetFiles(Path.Combine(project, "candidates"), "C-*.md").Length);
    }
}
