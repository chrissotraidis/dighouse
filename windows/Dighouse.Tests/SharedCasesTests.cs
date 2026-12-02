using System.Text.Json.Nodes;

namespace Dighouse.Tests;

/// Small questions with one right answer, asked of both apps (tests/fixtures/shared/cases.json).
/// The Swift tests ask the same in SharedFixtureTests.swift.
public class SharedCasesTests
{
    static readonly JsonObject Cases = Json.ParseObject(File.ReadAllText(Repo.Shared("cases.json")))!;

    static IEnumerable<JsonArray> Rows(string name) => ((JsonArray)Cases[name]!).Select(r => (JsonArray)r!);

    [Fact]
    public void ChatTitlesLoseBoxesAndCoordinates()
    {
        foreach (var row in Rows("chat_titles")) Assert.Equal(row[1].Str(), ChatThread.WithoutPlaces(row[0].Str()!));
    }

    [Fact]
    public void TheNewerEngineWins()
    {
        foreach (var row in Rows("newer_engine")) Assert.True(row[2].Bool() == Setup.Newer(row[0].Str()!, row[1].Str()!), row.ToJsonString());
    }

    [Fact]
    public void AShellCommandGetsAPlainName()
    {
        foreach (var row in Rows("command_words")) Assert.Equal(row[1].Str(), ChatModel.DescribeCommand(row[0].Str()!));
    }

    [Fact]
    public void LinksFromDataServicesGoToThePageAPersonReads()
    {
        foreach (var row in Rows("readable_links")) Assert.Equal(row[1].Str(), Source.Readable(row[0].Str()!));
    }

    [Fact]
    public void ASlashCommandIsReadFromADraft()
    {
        foreach (var row in Rows("slash_parse"))
        {
            var parsed = SlashCommands.Parse(row[0].Str()!);
            Assert.Equal(row[1].Str(), parsed?.name);
            Assert.Equal(row[2].Str(), parsed?.argument);
        }
        foreach (var row in Rows("slash_matches")) Assert.Equal(row[1].Strs(), SlashCommands.Matches(row[0].Str()!).Select(c => c.Id).ToList());
    }

    [Fact]
    public void AModelsTitleForAChatIsTidied()
    {
        foreach (var row in Rows("clean_titles")) Assert.Equal(row[1].Str(), AppState.CleanTitle(row[0].Str()!));
    }

    [Fact]
    public void ACommandIsSplitIntoWords()
    {
        foreach (var row in Rows("command_split")) Assert.Equal(row[1].Strs(), Engine.Words(row[0].Str()!));
    }

    [Fact]
    public void TheUsageLeftIsThatOfTheTighterWindow()
    {
        foreach (var row in Rows("usage_left")) Assert.Equal(row[1].Int(), ChatModel.Left((JsonObject)row[0]!));
    }

    [Fact]
    public void MentionsAreReadFromADraft()
    {
        foreach (var row in Rows("mentions_visible")) Assert.Equal(row[1].Str(), Mentions.Visible(row[0].Str()!));
        foreach (var row in Rows("mention_query")) Assert.Equal(row[1].Str(), Mentions.Query(row[0].Str()!));
    }

    [Fact]
    public void AToolCallGetsAnIconAndASentence()
    {
        foreach (var row in Rows("tool_lines")) Assert.Equal((row[2].Str()!, row[3].Str()!), ToolGuide.Describe(row[0].Str()!, (JsonObject)row[1]!));
    }

    [Fact]
    public void AMessageSentByAWorkflowShowsItsName()
    {
        foreach (var row in Rows("workflow_names")) Assert.Equal(row[1].Str(), ToolGuide.WorkflowSentAs(row[0].Str()!)?.Title);
    }

    [Fact]
    public void ARetryWaitsAsLongAsTheProviderAsks()
    {
        foreach (var row in Rows("retry_delay"))
            Assert.True(row[2].Num() == TimedResearch.RetryDelay((JsonObject)row[0]!, row[1].Int()!.Value, DateTimeOffset.Now), row.ToJsonString());
    }

    [Fact]
    public void APointFallsInThePlaceTheOpenDataNames()
    {
        foreach (var row in Rows("reach_place")) Assert.True(row[2].Str() == Reach.Place(row[0].Num()!.Value, row[1].Num()!.Value), row.ToJsonString());
    }

    [Fact]
    public void ANewerReleaseIsToldByItsNumbers()
    {
        foreach (var row in Rows("newer_release")) Assert.True(row[2].Bool() == Updates.IsNewer(row[0].Str()!, row[1].Str()!), row.ToJsonString());
    }

    [Fact]
    public void AProblemReportLosesItsCoordinates()
    {
        foreach (var row in Rows("clean_report")) Assert.Equal(row[1].Str(), ProblemReport.Clean(row[0].Str()!));
    }
}
