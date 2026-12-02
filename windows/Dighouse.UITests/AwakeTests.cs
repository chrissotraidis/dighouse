namespace Dighouse.UITests;

public class AwakeTests
{
    /// While the agent works the PC is held awake, and the hold is let go when the app closes. Windows answers each
    /// call with the state before it, which perf.log keeps, so letting go shows the hold was there. The timer that does
    /// this once stopped by itself, and the PC was never held.
    [Fact]
    public void WhileTheAgentWorksThePCStaysAwake()
    {
        var project = Running.FixtureProject("north-field");
        var log = "";
        using (var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-measure", "YES", "-openProject", project, "env:DIGHOUSE_FAKE_PAUSE=0.5"))
        {
            log = Path.Combine(app.Home, "AppData", "Local", "Dighouse", "perf.log");
            app.Press("Find and report back");
            Assert.True(Retry(() => File.Exists(log) && File.ReadAllText(log).Contains("awake held"), 30));
        }
        Assert.True(Retry(() => File.ReadAllText(log).Contains("awake let go, before 0x80000001"), 15));
    }

    static bool Retry(Func<bool> check, double seconds)
    {
        var until = DateTime.Now.AddSeconds(seconds);
        while (DateTime.Now < until) { try { if (check()) return true; } catch (IOException) { } Thread.Sleep(250); }
        return false;
    }
}

