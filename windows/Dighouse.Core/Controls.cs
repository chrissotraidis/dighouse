using System.Text;

namespace Dighouse;

/// The Markdown agents write, read into blocks (paragraphs, headings, lists, code and tables) and each line into runs
/// of plain, bold, italic, code and linked words. The app draws them; SwiftUI does this reading for the Mac.
public static class Markdown
{
    public enum Kinds { Paragraph, Heading, Bullet, Code, Table }

    /// Mark: the dot or the number of a list item. Rows: the cells of a table, the header first.
    public sealed record Block(Kinds Kind, string Text = "", string Mark = "", IReadOnlyList<IReadOnlyList<string>>? Rows = null);

    public sealed record Span(string Text, bool Bold = false, bool Italic = false, bool Code = false, string? Link = null);

    public static List<Block> Parse(string text)
    {
        var blocks = new List<Block>();
        var paragraph = new List<string>();
        List<string>? code = null;
        var table = new List<IReadOnlyList<string>>();
        (string mark, string item)? lastBullet = null;

        void Flush()
        {
            if (paragraph.Count > 0) { blocks.Add(new Block(Kinds.Paragraph, string.Join(" ", paragraph))); paragraph.Clear(); }
            if (table.Count > 0) { blocks.Add(new Block(Kinds.Table, Rows: table.ToList())); table.Clear(); }
        }

        foreach (var whole in text.Split('\n'))
        {
            var raw = whole.TrimEnd('\r');
            var line = raw.Trim(' ', '\t');
            if (line.StartsWith("```"))
            {
                if (code is not null) { blocks.Add(new Block(Kinds.Code, string.Join("\n", code))); code = null; }
                else { Flush(); code = []; }
                lastBullet = null;
                continue;
            }
            if (code is not null) { code.Add(raw); continue; }
            if (line.Length == 0) { Flush(); lastBullet = null; continue; }
            if (line.StartsWith('|') && line.EndsWith('|') && line.Length > 1)
            {
                if (table.Count == 0) Flush();
                var cells = line[1..^1].Split('|').Select(c => c.Trim(' ', '\t')).ToList();
                // The row of dashes under the header only marks it as a header.
                if (!cells.All(c => c.Length > 0 && c.All(ch => "-: ".Contains(ch)))) table.Add(cells);
                lastBullet = null;
                continue;
            }
            if (table.Count > 0) Flush();
            var dot = line.IndexOf('.');
            if (line.StartsWith('#'))
            {
                Flush();
                blocks.Add(new Block(Kinds.Heading, line.TrimStart('#').Trim(' ', '\t')));
                lastBullet = null;
            }
            else if (line.StartsWith("- ") || line.StartsWith("* ") || line.StartsWith("• "))
            {
                Flush();
                lastBullet = ("•", line[2..]);
                blocks.Add(new Block(Kinds.Bullet, line[2..], "•"));
            }
            else if (dot > 0 && line[..dot].All(char.IsDigit) && line[(dot + 1)..].StartsWith(' '))
            {
                Flush();
                lastBullet = (line[..(dot + 1)], line[(dot + 2)..]);
                blocks.Add(new Block(Kinds.Bullet, lastBullet.Value.item, lastBullet.Value.mark));
            }
            else if (raw.StartsWith("  ") && paragraph.Count == 0 && lastBullet is var (mark, item))
            {
                // An indented line under a list item is the rest of that item.
                lastBullet = (mark, item + " " + line);
                blocks[^1] = new Block(Kinds.Bullet, lastBullet.Value.item, mark);
            }
            else
            {
                paragraph.Add(line);
                lastBullet = null;
            }
        }
        if (code is not null) blocks.Add(new Block(Kinds.Code, string.Join("\n", code)));
        Flush();
        return blocks;
    }

    /// One line as runs of words: **bold**, *italic*, `code` and [links](https://example.org).
    public static List<Span> Inline(string text)
    {
        var spans = new List<Span>();
        Read(text, false, false, spans);
        return spans;
    }

    static void Read(string text, bool bold, bool italic, List<Span> spans)
    {
        var plain = new StringBuilder();
        void Flush()
        {
            if (plain.Length > 0) { spans.Add(new Span(plain.ToString(), bold, italic)); plain.Clear(); }
        }
        bool Word(int at) => at >= 0 && at < text.Length && char.IsLetterOrDigit(text[at]);

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\\' && i + 1 < text.Length && char.IsPunctuation(text[i + 1])) { plain.Append(text[++i]); continue; }
            if (c == '`')
            {
                var end = text.IndexOf('`', i + 1);
                if (end > i) { Flush(); spans.Add(new Span(text[(i + 1)..end], bold, italic, Code: true)); i = end; continue; }
            }
            if (c == '[')
            {
                var close = text.IndexOf("](", i + 1, StringComparison.Ordinal);
                var end = close > i ? text.IndexOf(')', close + 2) : -1;
                if (end > close && !text[(i + 1)..close].Contains('['))
                {
                    Flush();
                    var inner = new List<Span>();
                    Read(text[(i + 1)..close], bold, italic, inner);
                    spans.AddRange(inner.Select(s => s with { Link = text[(close + 2)..end].Trim() }));
                    i = end;
                    continue;
                }
            }
            if (c is '*' or '_')
            {
                var two = i + 1 < text.Length && text[i + 1] == c;
                var mark = two ? new string(c, 2) : c.ToString();
                var start = i + mark.Length;
                // An underscore inside a word (a file name, a tool name) is only an underscore.
                var opens = start < text.Length && !char.IsWhiteSpace(text[start]) && (c == '*' || !Word(i - 1));
                var end = opens ? text.IndexOf(mark, start + 1, StringComparison.Ordinal) : -1;
                while (end > 0 && (char.IsWhiteSpace(text[end - 1]) || (c == '_' && Word(end + mark.Length)) || (!two && end + 1 < text.Length && text[end + 1] == c && text[end - 1] != c)))
                    end = text.IndexOf(mark, end + 1, StringComparison.Ordinal);
                if (end > start)
                {
                    Flush();
                    Read(text[start..end], bold || two, italic || !two, spans);
                    i = end + mark.Length - 1;
                    continue;
                }
            }
            plain.Append(c);
        }
        Flush();
    }
}
