namespace Dighouse.Tests;

/// The Markdown agents write, as the app reads it before drawing it.
public class ControlsTests
{
    [Fact]
    public void MarkdownIsReadIntoBlocks()
    {
        var text = "# Search report\n\nTwo lines\nof one paragraph.\n\n- A bank\n  that runs north\n- A ditch\n1. First\n\n```\ncode  here\n```\n\n| Find | Rank |\n| --- | --- |\n| C-001 | A |\n";
        var blocks = Markdown.Parse(text);
        Assert.Equal([Markdown.Kinds.Heading, Markdown.Kinds.Paragraph, Markdown.Kinds.Bullet, Markdown.Kinds.Bullet, Markdown.Kinds.Bullet, Markdown.Kinds.Code, Markdown.Kinds.Table],
                     blocks.Select(b => b.Kind));
        Assert.Equal("Search report", blocks[0].Text);
        Assert.Equal("Two lines of one paragraph.", blocks[1].Text);
        Assert.Equal(("•", "A bank that runs north"), (blocks[2].Mark, blocks[2].Text));
        Assert.Equal(("1.", "First"), (blocks[4].Mark, blocks[4].Text));
        Assert.Equal("code  here", blocks[5].Text);
        Assert.Equal([["Find", "Rank"], ["C-001", "A"]], blocks[6].Rows!);
    }

    [Fact]
    public void ALineIsReadIntoBoldItalicCodeAndLinks()
    {
        var spans = Markdown.Inline("**Commands.** Type `/look`, read *this* and see [the page](https://example.org/a_b).");
        Assert.Equal(["Commands.", " Type ", "/look", ", read ", "this", " and see ", "the page", "."], spans.Select(s => s.Text));
        Assert.True(spans[0].Bold);
        Assert.True(spans[2].Code);
        Assert.True(spans[4].Italic);
        Assert.Equal("https://example.org/a_b", spans[6].Link);
    }

    [Fact]
    public void NamesWithUnderscoresAndLoneStarsStayAsTheyAre()
    {
        Assert.Equal(["Call find_place then find_data, 2 * 3 * 4."], Markdown.Inline("Call find_place then find_data, 2 * 3 * 4.").Select(s => s.Text));
        Assert.Equal("a * b", string.Concat(Markdown.Inline("a * b").Select(s => s.Text)));
    }
}
