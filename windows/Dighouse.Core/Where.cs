using System.Globalization;
using System.Net.Http;
using System.Text.Json.Nodes;

namespace Dighouse;

/// Where a project's ground is, read from its private folder. It is shown on this PC and written nowhere else.
public sealed record Whereabouts
{
    /// The boxes of ground the project holds, as west, south, east, north.
    public IReadOnlyList<double[]> Boxes { get; init; } = [];
    /// The nearest town, once the person asked for it. Kept with the other locations, in the private folder.
    public string? Near { get; init; }

    public bool IsEmpty => Boxes.Count == 0;
    public double Lon => IsEmpty ? 0 : (Boxes.Min(b => b[0]) + Boxes.Max(b => b[2])) / 2;
    public double Lat => IsEmpty ? 0 : (Boxes.Min(b => b[1]) + Boxes.Max(b => b[3])) / 2;
    /// The country or region the open data names here, such as Norway. Null outside them.
    public string? Region => IsEmpty ? null : Reach.Place(Lon, Lat);
    public double Km2 => Boxes.Sum(b => (b[2] - b[0]) * 111.32 * Math.Cos((b[1] + b[3]) / 2 * Math.PI / 180) * (b[3] - b[1]) * 110.54);

    /// "14.2 square km", with one decimal under 10.
    public static string SquareKm(double km2) => km2.ToString(km2 < 10 ? "0.0" : "0", CultureInfo.InvariantCulture) + " square km";

    /// "Norway · 3 areas · 14.2 square km", or as much of it as is known.
    public string Words => IsEmpty ? "No area set yet"
        : string.Join(" · ", new[] { Region, Boxes.Count > 1 ? $"{Boxes.Count} areas" : null, SquareKm(Km2) }.OfType<string>());

    /// Each fetched area's own box where the project kept it, or else the project's one box.
    public static Whereabouts Read(string root)
    {
        static bool Real(double[] b) => b.Length == 4 && b[2] > b[0] && b[3] > b[1] && (Math.Abs(b[0] + b[2]) > 0.02 || Math.Abs(b[1] + b[3]) > 0.02);
        JsonNode? Load(string file)
        {
            try { return Json.Parse(File.ReadAllText(Path.Combine(root, "private", "state", file))); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }
        static double[] Numbers(JsonNode? node) => node is JsonArray list ? list.Select(n => n.Num()).OfType<double>().ToArray() : [];
        var near = Load("near.json").Str("near");
        var areas = Load("terrains.json") is JsonObject terrains ? terrains.Select(t => Numbers(t.Value.At("lonlat"))).Where(Real).ToList() : [];
        if (areas.Count > 0) return new Whereabouts { Boxes = areas, Near = near };
        if (Numbers(Load("project.json").At("bbox")) is { } box && Real(box)) return new Whereabouts { Boxes = [box], Near = near };
        return new Whereabouts();
    }

    /// The state a USGS survey was flown in, from the survey's own name: "usgs:AZ_Yavapai_2_2021" is Arizona. Read on
    /// this PC, so it tells nobody. Null for ground whose name carries no state.
    public static string? UsState(IEnumerable<string> datasets)
    {
        var names = datasets.Where(d => d.StartsWith("usgs:") && d.Length > 7 && d[7] == '_').Select(d => States.GetValueOrDefault(d.Substring(5, 2))).OfType<string>().ToHashSet();
        return names.Count == 1 ? names.First() : null;
    }

    static readonly Dictionary<string, string> States = new()
    {
        ["AL"] = "Alabama", ["AK"] = "Alaska", ["AZ"] = "Arizona", ["AR"] = "Arkansas", ["CA"] = "California", ["CO"] = "Colorado", ["CT"] = "Connecticut",
        ["DE"] = "Delaware", ["FL"] = "Florida", ["GA"] = "Georgia", ["HI"] = "Hawaii", ["ID"] = "Idaho", ["IL"] = "Illinois", ["IN"] = "Indiana", ["IA"] = "Iowa",
        ["KS"] = "Kansas", ["KY"] = "Kentucky", ["LA"] = "Louisiana", ["ME"] = "Maine", ["MD"] = "Maryland", ["MA"] = "Massachusetts", ["MI"] = "Michigan",
        ["MN"] = "Minnesota", ["MS"] = "Mississippi", ["MO"] = "Missouri", ["MT"] = "Montana", ["NE"] = "Nebraska", ["NV"] = "Nevada", ["NH"] = "New Hampshire",
        ["NJ"] = "New Jersey", ["NM"] = "New Mexico", ["NY"] = "New York", ["NC"] = "North Carolina", ["ND"] = "North Dakota", ["OH"] = "Ohio", ["OK"] = "Oklahoma",
        ["OR"] = "Oregon", ["PA"] = "Pennsylvania", ["RI"] = "Rhode Island", ["SC"] = "South Carolina", ["SD"] = "South Dakota", ["TN"] = "Tennessee",
        ["TX"] = "Texas", ["UT"] = "Utah", ["VT"] = "Vermont", ["VA"] = "Virginia", ["WA"] = "Washington", ["WV"] = "West Virginia", ["WI"] = "Wisconsin", ["WY"] = "Wyoming",
    };

    static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(15), DefaultRequestHeaders = { { "User-Agent", "Dighouse (https://github.com/chrissotraidis/dighouse)" } } };

    /// The town nearest a point, as "Natchez, Mississippi". The Mac asks Apple Maps; Windows has no such service built
    /// in, so this asks OpenStreetMap's Nominatim, which then sees the point, as Apple would.
    public static async Task<string?> NearestTown(double lat, double lon)
    {
        try
        {
            var url = FormattableString.Invariant($"https://nominatim.openstreetmap.org/reverse?format=json&zoom=10&lat={lat}&lon={lon}");
            var address = Json.Parse(await web.GetStringAsync(url)).Obj("address");
            var town = address.Str("city") ?? address.Str("town") ?? address.Str("village") ?? address.Str("municipality") ?? address.Str("county");
            var near = string.Join(", ", new[] { town, address.Str("state") }.Where(s => !string.IsNullOrEmpty(s)));
            return near.Length == 0 ? null : near;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { return null; }
    }

    /// Ask for the town nearest the middle of the ground, and keep the answer in the project's private folder.
    public static async Task<string?> NameNearest(Whereabouts place, string root)
    {
        if (place.IsEmpty || await NearestTown(place.Lat, place.Lon) is not { } near) return null;
        try { File.WriteAllText(Path.Combine(root, "private", "state", "near.json"), new JsonObject { ["near"] = near }.ToJsonString()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return near;
    }

    /// A web map at the middle of the ground, for Open in Maps. The Mac opens Apple Maps; here it is OpenStreetMap.
    public string MapLink() => FormattableString.Invariant($"https://www.openstreetmap.org/?mlat={Lat:F5}&mlon={Lon:F5}#map=12/{Lat:F5}/{Lon:F5}");
}
