using System.Text.Json.Nodes;

namespace Dighouse.Tests;

public class SettingsTests
{
    [Fact]
    public void ValuesAreKeptUnderTheMacsKeyNames()
    {
        using var home = new Home();
        var file = Path.Combine(home.Folder, "settings.json");
        var s = new Settings(file);
        s.Set("look", "canopy");
        s.Set("onboarded", true);
        s.Set("sidebarWidth", 264.5);
        s.Encode("projects", new[] { new ProjectRef(@"C:\Users\A Person\Dighouse\hill", "Hill × 2") });
        s.Encode("recentModels", new[] { "primary/gpt-6.1-terra" });

        var again = new Settings(file);
        Assert.Equal("canopy", again.String("look"));
        Assert.True(again.Bool("onboarded"));
        Assert.Equal(264.5, again.Number("sidebarWidth"));
        Assert.Equal(["primary/gpt-6.1-terra"], again.Strings("recentModels"));
        Assert.Equal(new ProjectRef(@"C:\Users\A Person\Dighouse\hill", "Hill × 2"), again.Decode<List<ProjectRef>>("projects")!.Single());
        // The file is plain JSON a person, and funnel.py, can read: a list of {path, name}, with × written as itself.
        var raw = File.ReadAllText(file);
        Assert.Contains("Hill × 2", raw);
        Assert.Equal("Hill × 2", JsonNode.Parse(raw)!["projects"]![0]!["name"]!.GetValue<string>());

        again.Remove("look");
        Assert.Null(new Settings(file).String("look"));
    }

    [Fact]
    public void ALaunchArgumentStandsInWithoutBeingSaved()
    {
        using var home = new Home();
        var file = Path.Combine(home.Folder, "settings.json");
        new Settings(file).Set("look", "earth");
        var s = new Settings(file, ["-look", "graphite", "-tutorialDone", "YES", "-projects", "[]", "-sidebarWidth", "300"]);
        Assert.Equal("graphite", s.String("look"));
        Assert.True(s.Bool("tutorialDone"));
        Assert.Empty(s.Decode<List<ProjectRef>>("projects")!);
        Assert.Equal(300, s.Number("sidebarWidth"));
        Assert.Equal("earth", new Settings(file).String("look"));   // the file still holds what was saved
        s.Set("look", "canopy");                                     // a choice made in the app wins from then on
        Assert.Equal("canopy", s.String("look"));
    }
}
