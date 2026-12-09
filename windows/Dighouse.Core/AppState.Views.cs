using System.Text.Json.Nodes;

namespace Dighouse;

/// The pictures a find's card asks the tools for: its close views, the two flights over it, and the old maps beside
/// it. Each is one tool call, as on the Mac; the card follows the files as they arrive.
public sealed partial class AppState
{
    readonly HashSet<string> drawingViews = [];

    /// Where a find's close view in one style is kept: data/views/C-001-sky_view.png beside its candidates folder.
    public static string ViewPath(Candidate c, string style) => Path.Combine(Path.GetDirectoryName(c.Folder.TrimEnd('/', '\\')) ?? "", "data", "views", $"{c.Id}-{style}.png");

    /// The find's ground as a grid of heights, for the slice to point at and for Turn it in 3D.
    public static string SurfacePath(Candidate c) => Path.Combine(Path.GetDirectoryName(c.Folder.TrimEnd('/', '\\')) ?? "", "data", "views", $"{c.Id}-surface.json");

    static string RootOf(Candidate c) => Path.GetDirectoryName(c.Folder.TrimEnd('/', '\\')) ?? "";

    /// Draw a find's close views (find_views) if they are not on disk yet. Returns once they are, or on failure.
    public async Task EnsureViews(Candidate c)
    {
        var root = RootOf(c);
        if (!Engine.ToolsReady || (File.Exists(ViewPath(c, CloseViews.All[^1].Style)) && File.Exists(SurfacePath(c))) || !drawingViews.Add(root + c.Id)) return;
        try { await Engine.CallTool("find_views", new JsonObject { ["project"] = root, ["candidate"] = c.Id }); }
        catch (EngineError) { }
        finally { drawingViews.Remove(root + c.Id); }
    }

    /// Compare the oldest and newest dated flights over a find (compare_flights). The record changes on disk, and the
    /// card follows it.
    public async Task CompareFlights(Candidate c)
    {
        var root = RootOf(c);
        if (!Engine.ToolsReady || !drawingViews.Add(root + c.Id + "-flights")) return;
        try { await Engine.CallTool("compare_flights", new JsonObject { ["project"] = root, ["candidate"] = c.Id }); }
        catch (EngineError) { }
        finally { drawingViews.Remove(root + c.Id + "-flights"); }
    }

    /// Cut the old maps and the ground beside them to one square (old_map_views), for the find card.
    public async Task OldMapViews(Candidate c)
    {
        if (!Engine.ToolsReady) return;
        try { await Engine.CallTool("old_map_views", new JsonObject { ["project"] = RootOf(c), ["candidate"] = c.Id }); }
        catch (EngineError) { }
    }
}
