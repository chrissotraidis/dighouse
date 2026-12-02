namespace Dighouse.UITests;

public class DecideTests
{
    /// A person decides: the find is shown with what the agent suggests, a different decision asks for its reason and
    /// is written in the find's record through the tools, and Undo takes it back.
    [Fact]
    public void APersonDecidesAFindAndTakesItBack()
    {
        var project = Running.FixtureProject("north-field");
        var record = Path.Combine(project, "candidates", "C-001.md");
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-userName", "Ada Lovelace", "-openProject", project, "-layout", "chat");
        Assert.True(app.Says("What was found", 30));
        app.Press("Decide the strongest 5");
        Assert.True(app.Shows("Needs you · 5"));
        Assert.True(app.Says("C-001 Low bank × ditch"));
        Assert.True(app.Says("The agent says worth reporting."));
        Assert.True(app.Shows("Agree: worth reporting"));
        Assert.True(app.Says("Still open, and written beside your decision:"));
        app.Picture("decide-1440");

        // The card: the close view drawn nine ways, by its buttons and by the keys 1 to 9, and the case for and against.
        app.Press("Sky view");
        Assert.True(app.Says("Dark where little sky is seen: ditches and hollows. The find is ringed."));
        app.Keys(null, FlaUI.Core.WindowsAPI.VirtualKeyShort.KEY_4);
        Assert.True(app.Says("Lit from four directions. The find is ringed."));
        Assert.True(app.Shows("Hillshade, chosen"));
        Assert.True(app.Says("reasons for,"));
        Assert.True(app.Says("For and against are counted, not weighed: a count of reasons, not a probability."));
        app.Keys(null, FlaUI.Core.WindowsAPI.VirtualKeyShort.KEY_1);

        // Another decision than the suggestion waits for its reason.
        app.Press("Natural");
        Assert.True(app.Says("Natural: What makes it natural?"));
        Assert.False(app.Enabled("Record"));
        app.Type("What makes it natural?", "A stream bank, by its line on the old map.");
        app.Press("Record");
        Assert.True(app.Says("C-001 is recorded as natural feature, signed Ada Lovelace. Nothing was sent.", 30));
        Assert.True(app.Shows("Needs you · 4"));
        Assert.True(app.Shows("Done · 1"));
        Assert.Contains("A stream bank, by its line on the old map.", File.ReadAllText(record));

        app.Press("Done · 1");
        Assert.True(app.Says("1 decided here, 4 still waiting."));
        Assert.True(app.Says("Where these went"));
        app.Picture("decide-done-1440");
        app.Press("Undo C-001");
        Assert.True(app.Says("Undone", 30));
        Assert.True(app.Shows("Needs you · 5"));

        // The keys: S skips, the left arrow goes back, M asks for a reason, and Escape takes the choice back.
        app.Press("Needs you · 5");
        Assert.True(app.Says("1 of 5"));
        app.Keys(null, FlaUI.Core.WindowsAPI.VirtualKeyShort.KEY_S);
        Assert.True(app.Says("2 of 5"));
        app.Keys(null, FlaUI.Core.WindowsAPI.VirtualKeyShort.LEFT);
        Assert.True(app.Says("1 of 5"));
        app.Keys(null, FlaUI.Core.WindowsAPI.VirtualKeyShort.KEY_M);
        Assert.True(app.Says("Modern: What modern feature is it?"));
        app.Keys("What modern feature is it?", FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        Assert.True(app.Shows("Agree: worth reporting"));
        app.Press("Close Decide");
        Assert.True(app.Gone("Needs you · 5"));
    }

    /// A find's ground as a slice to point at and a model to turn, from its grid of heights, and back to the same find.
    [Fact]
    public void AFindsGroundTurnsIn3D()
    {
        var project = Running.FixtureProject("north-field");
        // A made-up grid of heights, 21 by 21 over 120 m, rising to the east.
        Directory.CreateDirectory(Path.Combine(project, "data", "views"));
        var z = string.Join(",", Enumerable.Range(0, 21 * 21).Select(k => (k % 21 * 0.1).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        File.WriteAllText(Path.Combine(project, "data", "views", "C-001-surface.json"), $$"""{"cells": [21, 21], "width_m": 120, "height_m": 120, "find": [0.5, 0.5], "z": [{{z}}]}""");
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openProject", project, "-layout", "chat");
        Assert.True(app.Says("What was found", 30));
        app.Press("Decide the strongest 5");
        Assert.True(app.Shows("Turn it in 3D", 30));
        Assert.True(app.Says("Point at the slice to read a height."));
        app.Press("Turn it in 3D");
        Assert.True(app.Says("120 m from side to side.", 20));
        app.Press("×4");
        Assert.True(app.Says("Heights are drawn ×4, so a low rise shows."));
        app.Picture("relief3d-1440");
        app.Press("Close the 3D view");
        Assert.True(app.Gone("Close the 3D view"));
        Assert.True(app.Says("1 of 5"));
    }

    /// The routine finds are agreed with together from their pictures, each recorded with its own reason.
    [Fact]
    public void RoutineFindsAreAgreedWithInBulk()
    {
        var project = Running.FixtureProject("south-field");
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-userName", "Ada Lovelace", "-openProject", project, "-openTab", "Records", "-layout", "workspace");
        Assert.True(app.Shows("Agree in bulk", 30));
        app.Press("Agree in bulk");
        Assert.True(app.Shows("Agree in bulk · 2"));
        app.Press("Agree in bulk · 2");
        Assert.True(app.Says("Untick any that look wrong; they move to Needs you."));
        Assert.True(app.Shows("Agree with 2"));
        app.Picture("decide-bulk-1440");
        app.Press("Agree with 2");
        Assert.True(app.Shows("Done · 2", 30));
        Assert.Contains("Agreed with the suggestion from", File.ReadAllText(Path.Combine(project, "candidates", "C-002.md")));
    }
}
