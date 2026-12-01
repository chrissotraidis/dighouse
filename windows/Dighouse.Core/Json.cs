using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dighouse;

/// Reading the loose JSON the engine and the tools send. Swift does this with [String: Any] and "as?"; here a missing or
/// mistyped value is null in the same way, so the code beside its Swift twin reads alike.
public static class Json
{
    /// Written as a person would write it: "×" and "°" stay as they are.
    public static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static readonly JsonSerializerOptions Indented = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true };

    public static JsonNode? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return JsonNode.Parse(text); } catch (JsonException) { return null; }
    }

    public static JsonObject? ParseObject(string? text) => Parse(text) as JsonObject;

    public static JsonNode? At(this JsonNode? node, string key) => node is JsonObject o && o.TryGetPropertyValue(key, out var v) ? v : null;

    public static string? Str(this JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    public static string? Str(this JsonNode? node, string key) => node.At(key).Str();

    public static double? Num(this JsonNode? node)
    {
        if (node is not JsonValue v) return null;
        if (v.TryGetValue<double>(out var d)) return d;
        if (v.TryGetValue<long>(out var l)) return l;
        if (v.TryGetValue<int>(out var i)) return i;
        return null;
    }
    public static double? Num(this JsonNode? node, string key) => node.At(key).Num();

    /// A whole number, as Swift's "as? Int" gives: 3 and 3.0 are whole, 3.5 and "3" are not.
    public static int? Int(this JsonNode? node)
    {
        var d = node.Num();
        return d is { } x && Math.Floor(x) == x && Math.Abs(x) < int.MaxValue ? (int)x : null;
    }
    public static int? Int(this JsonNode? node, string key) => node.At(key).Int();

    public static bool? Bool(this JsonNode? node) => node is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;
    public static bool? Bool(this JsonNode? node, string key) => node.At(key).Bool();

    public static JsonObject? Obj(this JsonNode? node, string key) => node.At(key) as JsonObject;

    /// The objects of a list; anything else in it is skipped.
    public static IEnumerable<JsonObject> Objs(this JsonNode? node) => node is JsonArray a ? a.OfType<JsonObject>() : [];
    public static IEnumerable<JsonObject> Objs(this JsonNode? node, string key) => node.At(key).Objs();

    public static List<string> Strs(this JsonNode? node) => node is JsonArray a ? a.Select(x => x.Str()).OfType<string>().ToList() : [];
    public static List<string> Strs(this JsonNode? node, string key) => node.At(key).Strs();

    /// A value as Swift prints it inside a string: text bare, numbers plain, the rest as JSON.
    public static string Shown(this JsonNode? node) => node switch
    {
        null => "null",
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        JsonValue v when v.TryGetValue<bool>(out var b) => b ? "true" : "false",
        _ => node.ToJsonString(Plain),
    };
}
