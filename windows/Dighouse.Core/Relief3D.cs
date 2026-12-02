using System.Text.Json.Nodes;

namespace Dighouse;

/// The ground around a find as a grid of heights, as find_views saves it (data/views/C-001-surface.json): 120 m
/// square, the find somewhere inside. The slice to point at and Turn it in 3D are drawn from it. Relief3D.Surface on
/// the Mac.
public sealed record Surface(double Width, double Depth, int Nx, int Ny, double FindX, double FindY, double[] Z)
{
    public static Surface? Load(string path)
    {
        JsonNode? json;
        try { json = Json.Parse(File.ReadAllText(path)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        if (json.At("cells") is not JsonArray { Count: 2 } cells || cells[0].Int() is not { } nx || cells[1].Int() is not { } ny || nx < 2 || ny < 2) return null;
        if (json.At("z") is not JsonArray z || z.Count != nx * ny) return null;
        var find = json.At("find") is JsonArray { Count: 2 } f && f[0].Num() is { } fx && f[1].Num() is { } fy ? (fx, fy) : (0.5, 0.5);
        return new Surface(json.Num("width_m") ?? 120, json.Num("height_m") ?? 120, nx, ny, find.Item1, find.Item2, z.Select(n => n.Num() ?? 0).ToArray());
    }

    /// The height at a cell, with cells past the edge taken from the edge.
    public double Height(int i, int j) => Z[Math.Clamp(j, 0, Ny - 1) * Nx + Math.Clamp(i, 0, Nx - 1)];

    /// The heights along a cut through the find, west to east or north to south, and how long the cut is: the same
    /// metres as the close view with the find in the middle, or less where the find is near the edge of the ground.
    public (double[] values, double length) Profile(bool northSouth, double metres = 60)
    {
        double[] whole; double along, across;
        if (northSouth)
        {
            var i = (int)Math.Round(FindX * (Nx - 1));
            (whole, along, across) = (Enumerable.Range(0, Ny).Select(j => Height(i, j)).ToArray(), FindY, Depth);
        }
        else
        {
            var j = (int)Math.Round(FindY * (Ny - 1));
            (whole, along, across) = (Enumerable.Range(0, Nx).Select(i => Height(i, j)).ToArray(), FindX, Width);
        }
        if (whole.Length <= 2 || across <= 0) return (whole, across);
        var middle = (int)Math.Round(along * (whole.Length - 1));
        var half = (int)(metres / 2 / across * (whole.Length - 1));
        var (from, to) = (Math.Max(middle - half, 0), Math.Min(middle + half, whole.Length - 1));
        return (whole[from..(to + 1)], across * (to - from) / (whole.Length - 1));
    }
}
