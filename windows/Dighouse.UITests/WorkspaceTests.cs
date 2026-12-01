namespace Dighouse.UITests;

public class WorkspaceTests
{
    /// A project opens with its chat beside its workspace: a find's record with its checks, the research record in
    /// Notes with links to the finds, and the sources that were read.
    [Fact]
    public void AProjectShowsItsRecordsNotesAndSources()
    {
        var project = Running.FixtureProject("north-field");
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openProject", project, "-openTab", "Records");
        Assert.True(app.Shows("Records, 9", 30));
        Assert.True(app.Says("The search so far"));   // the project's own page, with the chat's box, is beside it
        Assert.True(app.Says("candidates/C-001.md"));
        Assert.True(app.Says("Location kept on this PC"));
        Assert.True(app.Says("Probably no match in the sources read"));
        Assert.True(app.Says("In the ground"));
        Assert.True(app.Says("A yes is a weak check"));
        app.Picture("project-records-1440");

        // Another find: beside the chat the workspace is narrow, so the list of finds is a menu under the find's name.
        app.Press("C-001 Low bank × ditch");
        Assert.True(app.Says("No suggestion yet · 3"));
        app.Press("C-005 Measured rise 2");
        Assert.True(app.Says("candidates/C-005.md"));
        Assert.True(app.Says("No suggestion yet"));

        app.Press("Notes");
        Assert.True(app.Says("Research record: Shared fixture", 20));
        Assert.True(app.Shows("Runs"));
        app.Picture("project-notes-1440");
        app.Press("Method");
        Assert.True(app.Says("How searches in this project are done."));

        app.Press("Sources, 5");
        Assert.True(app.Says("5 sources for this project"));
        Assert.True(app.Shows("County survey 1974"));
        Assert.True(app.Says("1 not relevant: about another place or topic"));
        app.Picture("project-sources-1440");
    }
}
