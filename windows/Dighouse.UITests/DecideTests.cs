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
        Assert.True(app.Says("Probably no match in the sources read"));
        Assert.True(app.Shows("Agree: worth reporting"));
        Assert.True(app.Says("Still open, and written beside your decision:"));
        app.Picture("decide-1440");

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
        app.Press("Close");
        Assert.True(app.Gone("Needs you · 5"));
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
