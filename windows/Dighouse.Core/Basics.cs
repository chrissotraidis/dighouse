namespace Dighouse;

/// One notification when work a person waits for is done, and only when Dighouse is not in front. The app puts the
/// system's own way in here; without one (in tests), nothing is said.
public static class Notify
{
    public static Action<string, string> Say = (_, _) => { };
}
