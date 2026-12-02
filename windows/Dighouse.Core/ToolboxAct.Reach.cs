namespace Dighouse;

/// Rough outlines of where each kind of open data reaches, as longitude and latitude pairs in a row. The outlines are
/// in ToolboxView.Reach.cs, copied from ToolboxView.swift by scripts/port_swift_data.py; what is read from them is here, as in
/// the extension of Reach in ToolboxAct.swift.
public static partial class Reach
{
    /// A national ground model's outline by its name, for the registers that share it.
    static double[] Ring(string name) => National.FirstOrDefault(n => n.Name == name).Ring ?? [];

    /// The name of the place with open data under a point, as the data sources name where they reach: a national
    /// ground model's country, the United States, or Irish waters. Null elsewhere, where only worldwide sources reach.
    public static string? Place(double lon, double lat)
    {
        if (National.FirstOrDefault(n => Contains(n.Ring, lon, lat)) is { Name: not null } hit) return hit.Name;
        if (Registers.FirstOrDefault(r => Contains(r.Ring, lon, lat)) is { Name: not null } register) return register.Name;
        if (Contains(UnitedStates, lon, lat)) return "United States";
        if (Sonar.Length > 0 && Contains(Sonar[^1], lon, lat)) return "Irish waters";
        return null;
    }

    /// The country the open data names under a point, as its middle and its width and height in degrees, so a small map
    /// can show the whole of it. Null elsewhere.
    public static (double Lon, double Lat, double Width, double Height)? Frame(double lon, double lat)
    {
        var ring = National.FirstOrDefault(n => Contains(n.Ring, lon, lat)).Ring ?? (Contains(UnitedStates, lon, lat) ? UnitedStates : null);
        if (ring is null || ring.Length < 2) return null;
        var lons = ring.Where((_, i) => i % 2 == 0).ToArray();
        var lats = ring.Where((_, i) => i % 2 == 1).ToArray();
        return ((lons.Min() + lons.Max()) / 2, (lats.Min() + lats.Max()) / 2, lons.Max() - lons.Min(), lats.Max() - lats.Min());
    }

    /// Whether a ring of longitude, latitude pairs holds a point (the even-odd rule).
    public static bool Contains(double[] ring, double lon, double lat)
    {
        var inside = false;
        for (int i = 0, j = ring.Length - 2; i + 1 < ring.Length; j = i, i += 2)
        {
            var (xi, yi, xj, yj) = (ring[i], ring[i + 1], ring[j], ring[j + 1]);
            if (yi > lat != yj > lat && lon < (xj - xi) * (lat - yi) / (yj - yi) + xi) inside = !inside;
        }
        return inside;
    }
}
