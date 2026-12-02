namespace Dighouse;

/// Something in the project a message can point at with "@": a candidate, a tile, a source, a file or another project.
public sealed record Mention(Mention.Kinds Kind, string Label, string Detail, string Reference)
{
    public enum Kinds { Candidate, Tile, Source, File, Project }

    // Label is what follows "@" in the message. Detail is a second line in the list, to tell similar items apart.
    // Reference is what the agent is told the mention refers to.
    public string Id => Kind + ":" + Label;

    public string Icon => Kind switch
    {
        Kinds.Candidate => "mappin.circle",
        Kinds.Tile => "square.grid.3x3",
        Kinds.Source => "book",
        Kinds.File => "doc.text",
        _ => "folder",
    };
}

public static partial class Mentions
{
    /// The line that starts the references added to a sent message. Everything after it is for the agent, not shown in the chat.
    public const string Marker = "References for the @ mentions above:";

    /// The text of a message as the person wrote it, without the references added for the agent.
    public static string Visible(string text)
    {
        var at = text.IndexOf("\n\n" + Marker, StringComparison.Ordinal);
        return at < 0 ? text : text[..at];
    }

    /// The word being typed after "@", or null when the cursor is not in a mention.
    public static string? Query(string draft)
    {
        if (draft.StartsWith('/')) return null;
        var word = draft.Split(' ').Last();
        if (!word.StartsWith('@') || word.Contains('\n')) return null;
        return word[1..].ToLowerInvariant();
    }

    /// The draft with the mention being typed replaced by the one picked.
    public static string Insert(Mention m, string draft)
    {
        var words = draft.Split(' ').ToList();
        if (words.Count > 0) words.RemoveAt(words.Count - 1);
        words.Add("@" + m.Label);
        return string.Join(" ", words) + " ";
    }

    /// The message to send: the draft, then what each mention still in it refers to.
    public static string Expand(string draft, IEnumerable<Mention> picked)
    {
        var used = picked.Where(m => draft.Contains("@" + m.Label)).ToList();
        if (used.Count == 0) return draft;
        return draft + "\n\n" + Marker + "\n" + string.Join("\n", used.Select(m => $"- @{m.Label}: {m.Reference}"));
    }

    /// The project's own files. Downloaded data and the private folder are left out: one is huge, the other holds locations.
    public static List<string> Files(string root)
    {
        var found = new List<string>();
        void Walk(string dir, string prefix)
        {
            IEnumerable<string> entries;
            try { entries = Directory.EnumerateFileSystemEntries(dir).OrderBy(e => e, StringComparer.Ordinal).ToList(); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (var entry in entries)
            {
                if (found.Count >= 400) return;
                var name = Path.GetFileName(entry);
                var path = prefix + name;
                var top = path.Split('/')[0];
                if (top is "data" or "private" or ".git" || path.StartsWith('.')) continue;
                if (Directory.Exists(entry)) Walk(entry, path + "/"); else found.Add(path);
            }
        }
        Walk(root, "");
        found.Sort(StringComparer.Ordinal);
        return found;
    }

    /// The items that fit what has been typed after "@", best first.
    public static List<Mention> Matches(string query, IReadOnlyList<Mention> pool)
    {
        if (query.Length == 0) return pool.Take(12).ToList();
        var starts = pool.Where(m => m.Label.ToLowerInvariant().StartsWith(query)).ToList();
        var contains = pool.Where(m => !starts.Contains(m) && (m.Label.ToLowerInvariant().Contains(query) || m.Detail.ToLowerInvariant().Contains(query)));
        return starts.Concat(contains).Take(12).ToList();
    }
}
