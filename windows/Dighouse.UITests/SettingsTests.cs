namespace Dighouse.UITests;

public class SettingsTests
{
    /// The rest of Settings: Claude's account and checking a second model, the space used and a free key, the tools
    /// found by a word, how a request runs, and the line that says a newer version is out.
    [Fact]
    public void EveryPartOfSettingsSaysHowItStands()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-fakeLatest", "9.9.9");
        app.Press("Settings");
        Assert.True(app.Says("Claude Code is"));
        Assert.True(app.Shows("Add the key for OpenAI API key (optional)"));
        Assert.True(app.Shows("Add the key for Anthropic API key (optional)"));
        Assert.True(app.Says("Local vision model"));
        Assert.True(app.Says("Stops at $5 per project"));
        app.Press("Check GPT-6 Luna");
        Assert.True(app.Says("Poverty Point is in Louisiana", 30));

        app.Press("Data and keys");
        Assert.True(app.Says(" in all", 30));
        Assert.True(app.Says("Raw points no project holds"));
        app.Press("Add the token for Denmark's ground model");
        Assert.True(app.Shows("Paste the token for Denmark's ground model"));
        app.Picture("settings-data-1440");
        app.Press("Cancel");
        Assert.True(app.Gone("Paste the token for Denmark's ground model"));
        Assert.True(app.Shows("Check for a new version once a day, on"));

        app.Press("Tools");
        Assert.True(app.Says("68 tools ready", 30));
        app.Type("Search 68 tools", "slice");
        Assert.True(app.Says("Cuts a vertical slice through the raw points and measures the feature."));
        app.Picture("settings-tools-1440");

        app.Press("How it runs");
        Assert.True(app.Says("All four are ready"));
        app.Picture("settings-runs-1440");

        app.Press("About");
        Assert.True(app.Says("Dighouse 9.9.9 is out."));
        Assert.True(app.Shows("What is new"));
        app.Press("Check now");
        Assert.True(app.Shows("Dighouse 9.9.9 is out."));
        Assert.True(app.Shows("Report…"));
        app.Picture("settings-about-1440");
    }
}
