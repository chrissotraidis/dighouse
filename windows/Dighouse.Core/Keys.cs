using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;

namespace Dighouse;

/// Free keys and tokens that some open data services ask for. They sit in one file in Dighouse's own folder, which only
/// this person's account can open on Windows, where the tools look for them (src/dighouse/national.py, access_key).
public static class Keys
{
    public static string File => Paths.Keys;

    static JsonObject All() => Json.ParseObject(System.IO.File.Exists(File) ? System.IO.File.ReadAllText(File) : null) ?? [];

    public static string Read(string name) => All().Str(name) ?? "";

    public static void Write(string name, string value)
    {
        var all = All();
        var trimmed = value.Trim();
        if (trimmed.Length == 0) all.Remove(name); else all[name] = trimmed;
        var sorted = new JsonObject();
        foreach (var key in all.Select(p => p.Key).Order(StringComparer.Ordinal)) sorted[key] = all[key]!.DeepClone();
        Directory.CreateDirectory(Paths.Support);
        System.IO.File.WriteAllText(File, sorted.ToJsonString(Json.Indented));
    }

    static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(15) };

    /// Whether a key's own service takes it: true, false, or null when the service gave no clear answer. The key goes
    /// to that service and nowhere else. Denmark's token is tried on a question about its ground model, which the
    /// service answers only for a known token; OpenAlex refuses an unknown key outright.
    public static async Task<bool?> Accepted(string name, string key)
    {
        HttpRequestMessage request;
        switch (name)
        {
            case "dataforsyningen":
                request = new HttpRequestMessage(HttpMethod.Get, "https://api.dataforsyningen.dk/dhm_wcs_DAF?service=WCS&version=1.0.0&request=DescribeCoverage&coverage=dhm_terraen&token="
                    + Uri.EscapeDataString(key));
                break;
            case "openalex":
                request = new HttpRequestMessage(HttpMethod.Get, "https://api.openalex.org/works?per-page=1&select=id");
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
                break;
            default:
                return null;
        }
        try
        {
            using var reply = await web.SendAsync(request);
            return reply.StatusCode == HttpStatusCode.OK ? true : reply.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ? false : null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return null; }
    }
}
