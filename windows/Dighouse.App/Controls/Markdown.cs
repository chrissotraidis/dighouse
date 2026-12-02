using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Dighouse;

/// Pictures from disk. Each use gets its own picture: WinUI draws a picture shared between screens empty once the
/// first screen that drew it is gone. Windows keeps the decoded file, so a second use costs little.
public static class Images
{
    /// The time each file was first read, to tell a file drawn again (a slice at another stretch) from one unchanged.
    static readonly Dictionary<string, double> firstSeen = [];
    static readonly HashSet<string> redrawn = [];

    public static BitmapImage? Load(string path)
    {
        if (ProjectStore.Modified(path) is not { } stamp) return null;
        // The system keeps pictures by their address. A file drawn again has the same address, so from then on it is
        // told to read the file.
        if (!firstSeen.TryAdd(path, stamp) && firstSeen[path] != stamp) redrawn.Add(path);
        try
        {
            return new BitmapImage
            {
                CreateOptions = redrawn.Contains(path) ? BitmapCreateOptions.IgnoreImageCache : BitmapCreateOptions.None,
                UriSource = new Uri(path),
            };
        }
        catch (Exception e) when (e is UriFormatException or IOException) { return null; }
    }

    /// A picture that fills its box, cut at the sides, with rounded corners.
    public static FrameworkElement Filling(ImageSource picture, double radius = 0) => new Border
    {
        CornerRadius = new CornerRadius(radius), Background = new ImageBrush { ImageSource = picture, Stretch = Stretch.UniformToFill },
    };

    /// A picture drawn whole, no taller than this, with rounded corners.
    public static FrameworkElement Whole(ImageSource picture, double maxHeight, double radius = 8)
    {
        var image = new Image { Source = picture, Stretch = Stretch.Uniform, MaxHeight = maxHeight, HorizontalAlignment = HorizontalAlignment.Left };
        return new Border { Child = image, CornerRadius = new CornerRadius(radius), HorizontalAlignment = HorizontalAlignment.Left };
    }

    /// A picture's ground around a point given as fractions (0,0 top left), the part shown a fraction of the picture
    /// across. Kept inside the picture, so a find near an edge sits off centre rather than beside an empty band.
    public static FrameworkElement Around(ImageSource picture, double x, double y, double side, double radius = 0)
    {
        var half = Math.Clamp(side, 0.02, 1) / 2;
        var brush = new ImageBrush { ImageSource = picture, Stretch = Stretch.UniformToFill };
        brush.RelativeTransform = new ScaleTransform
        {
            ScaleX = 0.5 / half, ScaleY = 0.5 / half, CenterX = Math.Clamp(x, half, 1 - half), CenterY = Math.Clamp(y, half, 1 - half),
        };
        return new Border { CornerRadius = new CornerRadius(radius), Background = brush };
    }
}

/// Renders the Markdown agents write: paragraphs, headings, lists, code blocks and tables.
public static class MarkdownText
{
    static readonly FontFamily Mono = new("Cascadia Mono, Consolas");

    /// One line of words with its bold, italic, code and links.
    public static TextBlock Line(string text, double size = 14, Brush? color = null, Windows.UI.Text.FontWeight? weight = null, Action<string>? follow = null)
    {
        var block = new TextBlock
        {
            FontSize = size * Theme.Scale, Foreground = color ?? Theme.Text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true,
            LineHeight = size * Theme.Scale * 1.45, FontWeight = weight ?? Ui.Regular,
        };
        foreach (var span in Markdown.Inline(text))
        {
            var run = new Run { Text = span.Text };
            if (span.Bold) run.FontWeight = Ui.Semibold;
            if (span.Italic) run.FontStyle = Windows.UI.Text.FontStyle.Italic;
            if (span.Code) { run.FontFamily = Mono; run.FontSize = size * Theme.Scale * 0.93; }
            if (span.Link is { } link && Uri.TryCreate(link, UriKind.Absolute, out var url) && url.Scheme is "http" or "https")
            {
                var hyperlink = new Hyperlink { NavigateUri = url, Foreground = Theme.Accent };
                hyperlink.Inlines.Add(run);
                block.Inlines.Add(hyperlink);
            }
            else if (span.Link is { Length: > 0 } local && follow is not null && !local.Contains("://"))
            {
                // A link to one of the project's own files: the page that shows the text says where it goes.
                var hyperlink = new Hyperlink { Foreground = Theme.Accent };
                hyperlink.Inlines.Add(run);
                hyperlink.Click += (_, _) => follow(local);
                block.Inlines.Add(hyperlink);
            }
            else block.Inlines.Add(run);
        }
        return block;
    }

    public static FrameworkElement Make(string text, Action<string>? follow = null)
    {
        var parts = new StackPanel { Spacing = 10 };
        foreach (var block in Markdown.Parse(text))
        {
            switch (block.Kind)
            {
                case Markdown.Kinds.Paragraph: parts.Children.Add(Line(block.Text, follow: follow)); break;
                case Markdown.Kinds.Heading: parts.Children.Add(Line(block.Text, 15, weight: Ui.Semibold).Margin(0, 4, 0, 0)); break;
                case Markdown.Kinds.Bullet:
                    var mark = Ui.Text(block.Mark, 14, color: Theme.Dim).Top();
                    mark.MinWidth = 14;
                    mark.TextAlignment = TextAlignment.Right;
                    parts.Children.Add(Ui.H(8, VerticalAlignment.Top, mark, Line(block.Text, follow: follow).Fill()));
                    break;
                case Markdown.Kinds.Code:
                    var code = new TextBlock
                    {
                        Text = block.Text, FontFamily = Mono, FontSize = 12 * Theme.Scale, Foreground = Theme.Dim, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true,
                    };
                    parts.Children.Add(Ui.Box(code, Theme.Black(0.3), 8, new Thickness(10)));
                    break;
                case Markdown.Kinds.Table: parts.Children.Add(Table(block.Rows ?? [], follow)); break;
            }
        }
        return parts;
    }

    static FrameworkElement Table(IReadOnlyList<IReadOnlyList<string>> rows, Action<string>? follow)
    {
        var grid = new Grid { ColumnSpacing = 14 };
        var columns = rows.Count == 0 ? 0 : rows.Max(r => r.Count);
        for (var c = 0; c < columns; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var r = 0; r < rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (r > 0)
            {
                var line = Pieces.Hairline().Top();
                Grid.SetRow(line, r);
                Grid.SetColumnSpan(line, Math.Max(columns, 1));
                grid.Children.Add(line);
            }
            for (var c = 0; c < rows[r].Count; c++)
            {
                var cell = Line(rows[r][c], 13, r == 0 ? Theme.Text : Theme.Dim, r == 0 ? Ui.Semibold : Ui.Regular, follow).Margin(0, 8);
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }
        return Pieces.Panel(grid.Margin(12, 0), radius: 10);
    }
}
