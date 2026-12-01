namespace Dighouse.Tests;

/// What the chat makes of its items and of the words typed into the message box.
public class ChatViewTests
{
    static ChatItem Step(string id, string tool = "find_place", ChatItem.States state = ChatItem.States.Done) =>
        new() { Id = id, Kind = ChatItem.Kinds.Step, Text = "Step " + id, Tool = tool, State = state };

    [Fact]
    public void ALongRunOfStepsFoldsIntoOneLine()
    {
        var items = new List<ChatItem> { new() { Id = "u", Kind = ChatItem.Kinds.User, Text = "Search" } };
        items.AddRange(Enumerable.Range(1, 6).Select(n => Step("s" + n)));
        items.Add(new ChatItem { Id = "a", Kind = ChatItem.Kinds.Agent, Text = "Done." });
        var blocks = ChatBlock.Group(items, live: false);
        Assert.Equal(["u", "run-s1", "a"], blocks.Select(b => b.Id));
        Assert.Equal(6, blocks[1].Steps!.Count);
    }

    [Fact]
    public void WhileTheAgentWorksItsThreeLatestStepsStayInView()
    {
        var items = Enumerable.Range(1, 8).Select(n => Step("s" + n)).ToList();
        var blocks = ChatBlock.Group(items, live: true);
        Assert.Equal(["run-s1", "s6", "s7", "s8"], blocks.Select(b => b.Id));
        Assert.Equal(5, blocks[0].Steps!.Count);
        // Three steps and the three kept in view are not worth folding.
        Assert.Equal(6, ChatBlock.Group(items.Take(6).ToList(), live: true).Count);
    }

    [Fact]
    public void AStepWithACardOrAPictureIsNeverFolded()
    {
        var items = Enumerable.Range(1, 4).Select(n => Step("s" + n)).ToList();
        items.Add(new ChatItem { Id = "offer", Kind = ChatItem.Kinds.Step, Text = "Offered a project", Tool = "suggest_project" });
        items.AddRange(Enumerable.Range(5, 4).Select(n => Step("s" + n)));
        var blocks = ChatBlock.Group(items, live: false);
        Assert.Equal(["run-s1", "offer", "run-s5"], blocks.Select(b => b.Id));
    }

    [Fact]
    public void WaitingOnHelpersAgainAndAgainReadsAsOneWait()
    {
        var items = Enumerable.Range(1, 5).Select(n => new ChatItem { Id = "w" + n, Kind = ChatItem.Kinds.Step, Text = "Waiting for helpers", Tool = "sub-agent" }).ToList();
        var blocks = ChatBlock.Group(items, live: false);
        Assert.Equal(["w5"], blocks.Select(b => b.Id));
    }

    [Fact]
    public void AFailureIsSaidInPlainWords()
    {
        Assert.Equal("The usage limit was reached", Recovery.Explain("You've hit your usage limit.").title);
        Assert.Equal("The archaeology tools did not start", Recovery.Explain("MCP startup failed for dighouse").title);
        Assert.Equal("The connection dropped", Recovery.Explain("stream disconnected before completion").title);
        Assert.Contains("this PC", Recovery.Explain("network unreachable").advice);
        Assert.Equal("That did not work", Recovery.Explain("something odd").title);
    }

    [Theory]
    [InlineData("Poverty Point", "Poverty Point")]
    [InlineData("  Newark Earthworks, Ohio ", "Newark Earthworks, Ohio")]
    [InlineData("what is at Poverty Point", null)]
    [InlineData("Is there lidar here?", null)]
    [InlineData("/look", null)]
    [InlineData("@C-001", null)]
    [InlineData("a b c d e f", null)]
    [InlineData("ab", null)]
    public void ShortWordsOnHomeReadAsAPlace(string draft, string? place) => Assert.Equal(place, Typed.Place(draft));
}
