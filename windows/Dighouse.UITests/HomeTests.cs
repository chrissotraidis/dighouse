using System.Text.Json;
using FlaUI.Core.WindowsAPI;

namespace Dighouse.UITests;

public class HomeTests
{
    [Fact]
    public void TheTimedSheetShowsTheChosenProjectSpendLimit()
    {
        using var app = new Running(null, "-onboarded", "YES", "env:DIGHOUSE_FAKE_ACCOUNT=apiKey");
        app.Press("Find something");
        Assert.True(app.Shows("Stops at $5 per project"));
        app.Press("$10");
        Assert.True(app.Shows("Stops at $10 per project"));
        app.Press("Cancel");
        app.Press("Find something");
        Assert.True(app.Shows("Stops at $10 per project"));
    }

    /// A first visit to Home: what Dighouse is, the one main action, the first project, and the ways to start.
    [Theory]
    [InlineData("1440x900")]
    [InlineData("1280x800")]
    public void AFirstVisitShowsTheWaysIn(string size)
    {
        using var app = new Running(null, "-windowSize", size, "-onboarded", "YES");
        var tag = size.Split('x')[0];
        Assert.True(app.Says("Help find what the forest is hiding."));
        Assert.True(app.Shows("Find something"));
        Assert.True(app.Shows("Start your first project"));
        Assert.True(app.Shows("1. It searches"));
        Assert.True(app.Shows("Pick a place"));
        Assert.True(app.Shows("Suggest a place"));
        Assert.True(app.Shows("Test it blind"));
        Assert.True(app.Shows("Open a project folder…"));
        Assert.True(app.Says("Places to start"));
        Assert.True(app.Shows("Cahokia"));
        Assert.False(app.Shows("Poverty Point", 1));
        app.Picture($"home-first-{tag}");

        app.Press("Show all 10 sites");
        Assert.True(app.Shows("Poverty Point"));
        Assert.True(app.Shows("Show fewer"));

        // Find something says what it will do and asks how long, before anything starts.
        app.Press("Find something");
        Assert.True(app.Says("Unattended multi-hour searches need an OpenAI API key"));
        Assert.True(app.Shows("Open Settings"));
        Assert.False(app.Shows("Start", 1));
        app.Picture($"home-find-something-{tag}");
        app.Press("Cancel");
        Assert.False(app.Shows("8 hours", 1));

        // Test it blind lists the known sites, on land and under water, and starts nothing until one is pressed.
        app.Press("Test it blind");
        Assert.True(app.Says("Test it on a known site"));
        Assert.True(app.Shows("Maiden Castle"));
        Assert.True(app.Says("Under water"));
        Assert.True(app.Says("Tests: wrecks on the lake bed"));
        app.Picture($"test-picker-{tag}");
        app.Press("Cancel");
        Assert.True(app.Gone("Maiden Castle"));

        // Suggest a place shows what the agent will do, with Start.
        app.Press("Suggest a place");
        Assert.True(app.Says("proposes three searches, each with the closest published study."));
        app.Press("Cancel");
    }

    /// Short words in Home's message box read as a place, and offer a quick look, the area, or the whole search.
    [Fact]
    public void APlaceTypedOnHomeOffersWhatIsThis()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES");
        app.Type("Message", "Poverty Point");
        Assert.True(app.Shows("What is this?"));
        Assert.True(app.Shows("Choose the area"));
        Assert.True(app.Shows("Find and report back"));
        app.Picture("home-typed-place-1440");
        app.Type("Message", "Is there open lidar over Poverty Point?");
        Assert.False(app.Shows("What is this?", 1));
    }

    /// Someone coming back sees their own work: a greeting, where they left off, and the finds that wait for them.
    [Fact]
    public void SomeoneComingBackSeesTheirWork()
    {
        var projects = new[] { "North field", "South field" }.Select(name => new { path = Running.FixtureProject(name.ToLowerInvariant().Replace(' ', '-')), name }).ToArray();
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-userName", "Ada Lovelace", "-projects", JsonSerializer.Serialize(projects));
        Assert.True(app.Says(", Ada."));
        Assert.True(app.Says("Where you left off"));
        Assert.True(app.Says("Waiting for you", 20));
        Assert.True(app.Says("2 projects · 18 finds"));
        Assert.True(app.Shows("Find something"));
        Assert.False(app.Shows("Start your first project", 1));
        app.Picture("home-desk-1440");
        app.Press("By project");
        Assert.True(app.Shows("Decide"));
    }

    /// Ctrl+K jumps to a page or a command by a few letters.
    [Fact]
    public void TheKeyboardJumpsToAPage()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES");
        Assert.True(app.Shows("Find something", 30));
        // The keys go to whichever window is in front; after other tests that can take a moment to be this one.
        for (var tries = 0; tries < 3; tries++)
        {
            app.Keys(null, VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_K);
            if (app.Shows("Jump to a project, chat, find, page or command", 3)) break;
        }
        Assert.True(app.Shows("Jump to a project, chat, find, page or command"));
        Assert.True(app.Shows("New chat"));
        app.Type("Jump to a project, chat, find, page or command", "looks");
        Assert.True(app.Shows("Settings: How it looks"));
        app.Picture("jump-1440");
        app.Press("Settings: How it looks");
        Assert.True(app.Shows("Earth, chosen"));
    }
}
