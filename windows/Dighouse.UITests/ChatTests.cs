using FlaUI.Core.WindowsAPI;

namespace Dighouse.UITests;

public class ChatTests
{
    /// A question from Home runs a chat: the agent says what it will do, calls a tool, and answers. The step opens to
    /// show the tool and what came back.
    [Theory]
    [InlineData("1440x900")]
    [InlineData("1280x800")]
    public void AChatRunsAToolAndShowsItsResult(string size)
    {
        using var app = new Running(null, "-windowSize", size, "-onboarded", "YES", "env:DIGHOUSE_FAKE_PAUSE=0.1");
        app.Type("Message", "Is there open lidar over Poverty Point?");
        app.Press("Send");
        Assert.True(app.Says("Is there open lidar over Poverty Point?"));
        Assert.True(app.Shows("Looked up Poverty Point", 30));
        Assert.True(app.Says("It has open USGS lidar.", 30));
        Assert.True(app.Shows("Ask again", 20));
        Assert.True(app.Shows("Copy the chat up to here, to try something else"));
        Assert.True(app.Says("% full"));
        // The picture is taken with the step closed: opened, it shows where the place is, and no picture in the docs does.
        app.Picture($"chat-{size.Split('x')[0]}");
        app.Press("Looked up Poverty Point");
        Assert.True(app.Says("find_place"));
        Assert.True(app.Says("query: Poverty Point"));
        // The chat is in the sidebar, under Chats, and the message box is ready for the next message.
        Assert.True(app.Says("Chats"));
        Assert.False(app.Enabled("Send"));
        app.Press("Ask again");
        Assert.True(app.Shows("Stop the run", 10));
        Assert.True(app.Shows("Ask again", 20));
        Assert.True(app.Says("It has open USGS lidar."));
    }

    /// "/" lists the commands, one that cannot run says why, and /help writes the list into the chat.
    [Fact]
    public void SlashCommandsAreListedAndRun()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openPage", "chat");
        Assert.True(app.Says("What are you looking for?"));
        Assert.True(app.Shows("Or ask a question") || app.Says("Or ask a question"));
        app.Type("Message", "/");
        Assert.True(app.Shows("/research"));
        Assert.True(app.Shows("/whatis"));
        Assert.True(app.Says("Needs a project"));
        app.Picture("chat-commands-1440");
        app.Type("Message", "/he");
        Assert.True(app.Shows("/help"));
        Assert.False(app.Shows("/research", 1));
        app.Press("/help");
        Assert.True(app.Says("Shortcuts"));
        Assert.True(app.Says("Ctrl+K Jump to a project, chat, find, page or command"));
        // A command that needs a project says so in the chat, with what to do.
        app.Type("Message", "/look");
        app.Press("/look");
        Assert.True(app.Says("/look can't run yet: needs a project."));
    }

    /// A project's chat takes a second and a third message. The stand-in engine answers each with the same items, as
    /// a replay does; the chat once closed on the second one.
    [Fact]
    public void AProjectChatTakesMoreThanOneMessage()
    {
        var project = Running.FixtureProject("north-field");
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openProject", project, "-layout", "split");
        Assert.True(app.Says("The search so far", 30));
        foreach (var words in new[] { "What is here?", "And what else is here?", "And a third?" })
        {
            app.Type("Message", words);
            app.Press("Send");
            Assert.True(app.Says(words, 20));
            Assert.True(app.Shows("Send", 30));
        }
        Assert.True(app.Says("Looked up Poverty Point"));
    }

    /// In a project, "@" lists its finds, and a workflow from the menu starts a run that can be stopped.
    [Fact]
    public void AProjectChatMentionsFindsAndOffersItsWorkflows()
    {
        var project = Running.FixtureProject("north-field");
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openProject", project);
        Assert.True(app.Says("The search so far", 30));
        Assert.True(app.Says("Next: look at 1 tile"));
        Assert.True(app.Shows("Only look at 1 tile"));
        Assert.True(app.Says("What was found"));
        app.Type("Message", "Compare @C-00");
        Assert.True(app.Shows("@C-001"));
        Assert.True(app.Shows("@C-009"));
        app.Picture("chat-mentions-1440");
        app.Press("@C-002");
        Assert.True(app.Says("@C-002"));
        app.Press("Workflows");
        Assert.True(app.Says("Workflows for this project"));
        Assert.True(app.Shows("Open the Toolbox"));
        app.Picture("chat-workflows-1440");
    }

    /// A run can always be stopped: Stop is in the message box while the agent works, and the box is ready again after.
    [Fact]
    public void ARunCanBeStopped()
    {
        using var app = new Running(null, "env:DIGHOUSE_FAKE_PAUSE=0.7", "-windowSize", "1440x900", "-onboarded", "YES", "-openPage", "chat");
        app.Type("Message", "Is there open lidar over Poverty Point?");
        app.Press("Send");
        Assert.True(app.Says("look up Poverty Point", 30));   // the agent has begun
        Assert.True(app.Shows("Stop the run"));
        app.Picture("chat-running-1440");
        app.Press("Stop the run");
        Assert.True(app.Gone("Stop the run"));
        Assert.False(app.Says("It has open USGS lidar.", 4));
        Assert.True(app.Shows("Edit and send again"));
    }

    /// Return sends the message, and the model's pill opens the list of models with how hard the model thinks.
    [Fact]
    public void ReturnSendsAndTheModelIsChosenInTheBox()
    {
        using var app = new Running(null, "-windowSize", "1440x900", "-onboarded", "YES", "-openPage", "chat");
        app.Press("Model: GPT-6.1 Terra");
        Assert.True(app.Says("Thinking"));
        Assert.True(app.Shows("GPT-6 Luna"));
        app.Picture("chat-model-1440");
        app.Press("GPT-6 Luna");
        Assert.True(app.Shows("Model: GPT-6 Luna"));
        Assert.Contains("\"model\": \"gpt-6-luna\"", app.Settings);
        app.Type("Message", "Is there open lidar over Poverty Point?");
        app.Keys("Message", VirtualKeyShort.ENTER);
        Assert.True(app.Shows("Looked up Poverty Point", 30));
    }
}
