using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dighouse;

/// What the app remembers between launches. The Mac keeps these in UserDefaults (com.chrissotraidis.dighouse); Windows
/// keeps the same keys in settings.json in Dighouse's own folder. A launch argument "-key value" stands in for a saved
/// value without being saved, as on the Mac, so a check can run with its own projects list or look.
public sealed class Settings
{
    public static Settings Shared { get; set; } = new(Path.Combine(Paths.Support, "settings.json"), Environment.GetCommandLineArgs().Skip(1));

    readonly string file;
    readonly JsonObject saved;
    readonly Dictionary<string, string> forNow = [];
    readonly object gate = new();

    /// Told the key that changed, on the thread that changed it.
    public event Action<string>? Changed;

    public Settings(string file, IEnumerable<string>? arguments = null)
    {
        this.file = file;
        JsonObject? read = null;
        try { if (File.Exists(file)) read = Json.ParseObject(File.ReadAllText(file, Encoding.UTF8)); } catch (IOException) { }
        saved = read ?? [];
        var args = (arguments ?? []).ToList();
        for (var i = 0; i + 1 < args.Count; i++)
        {
            if (args[i].Length > 1 && args[i][0] == '-' && !char.IsDigit(args[i][1])) forNow[args[i][1..]] = args[++i];
        }
    }

    JsonNode? Node(string key)
    {
        lock (gate)
        {
            if (forNow.TryGetValue(key, out var text))
            {
                // An argument is text. JSON in it (a list of projects) is read as JSON, as is true, false or a number.
                return Json.Parse(text) is { } parsed && parsed is not JsonValue ? parsed
                    : JsonValue.Create(text);
            }
            return saved.TryGetPropertyValue(key, out var v) ? v?.DeepClone() : null;
        }
    }

    /// What this launch was told for a key, and nothing that was saved.
    public string? Launch(string key)
    {
        lock (gate) return forNow.GetValueOrDefault(key);
    }

    public string? String(string key) => Node(key) is JsonValue v ? (v.TryGetValue<string>(out var s) ? s : v.ToJsonString()) : null;

    public bool Bool(string key, bool otherwise = false)
    {
        var n = Node(key);
        if (n.Bool() is { } b) return b;
        return n.Str()?.ToUpperInvariant() switch { "YES" or "TRUE" or "1" => true, "NO" or "FALSE" or "0" => false, _ => otherwise };
    }

    public double? Number(string key)
    {
        var n = Node(key);
        return n.Num() ?? (double.TryParse(n.Str(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null);
    }

    public int Int(string key, int otherwise = 0) => Number(key) is { } d ? (int)d : otherwise;

    /// A list or an object kept under a key: the projects list, the chats of each folder.
    public JsonNode? Json_(string key) => Node(key) is { } n and not JsonValue ? n : null;

    public List<string> Strings(string key) => Node(key).Strs();

    public T? Decode<T>(string key)
    {
        try { return Json_(key) is { } n ? n.Deserialize<T>(Json.Plain) : default; } catch (JsonException) { return default; }
    }

    public void Set(string key, JsonNode? value)
    {
        lock (gate)
        {
            forNow.Remove(key);
            if (value is null) saved.Remove(key); else saved[key] = value.DeepClone();
            Write();
        }
        Changed?.Invoke(key);
    }

    public void Set(string key, string? value) => Set(key, value is null ? null : JsonValue.Create(value));
    public void Set(string key, bool value) => Set(key, JsonValue.Create(value));
    public void Set(string key, double value) => Set(key, JsonValue.Create(value));
    public void Set(string key, int value) => Set(key, JsonValue.Create(value));
    public void Encode<T>(string key, T value) => Set(key, JsonSerializer.SerializeToNode(value, Json.Plain));
    public void Remove(string key) => Set(key, (JsonNode?)null);

    /// Written beside the file and swapped in whole, so a crash never leaves half a file.
    void Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var tmp = file + ".tmp";
            File.WriteAllText(tmp, saved.ToJsonString(Json.Indented) + "\n", new UTF8Encoding(false));
            File.Move(tmp, file, overwrite: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
