using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace Dighouse;

/// What opens over the window: Ctrl+K, Find a chat, and what a way to start will do. A click beside it, or Escape, closes it.
public sealed class SheetLayer : View
{
    static AppState App => Dighouse.App.State;

    protected override UIElement Build()
    {
        Watch(App, nameof(AppState.Jumping), nameof(AppState.FindingChat), nameof(AppState.Previewing), nameof(AppState.TestPicking), nameof(AppState.Reviewing), nameof(AppState.ReportShown));
        Watch(App, "rename", () =>
        {
            if (App.RenameRequest is not { } thread) return;
            App.RenameRequest = null;
            _ = Sidebar.Rename(this, thread);
        }, nameof(AppState.RenameRequest));
        FrameworkElement? sheet = null;
        Action close = () => { };
        var high = false;
        if (App.Jumping) (sheet, close, high) = (new CommandPalette(), () => App.Jumping = false, true);
        else if (App.FindingChat) (sheet, close) = (new FindChatSheet(), () => App.FindingChat = false);
        else if (App.Previewing is { } flow) (sheet, close) = (new StartSheet(flow), () => App.Previewing = null);
        else if (App.Reviewing) (sheet, close) = (new DecideView(), () => App.Reviewing = false);
        else if (App.ReportShown is { } report) (sheet, close) = (new ReportSheet(report), () => App.ReportShown = null);
        else if (App.TestPicking)
        {
            var words = Ui.V(14, HorizontalAlignment.Center, Pieces.EmptyDrawing("dig.grid"), Ui.Text("Test it blind", 19, Ui.Semibold),
                Ui.Text("The blind test comes in a later step of the Windows loop (W5).", 13.5, color: Theme.Dim, wrap: true).MaxWidth(360),
                new SecondaryButton("Close", action: () => App.TestPicking = false));
            (sheet, close) = (words.Margin(24), () => App.TestPicking = false);
        }
        if (sheet is null) return new Border();
        var veil = new Border { Background = Theme.Black(0.35) };
        veil.Tapped += (_, _) => close();
        var card = new Border
        {
            Child = sheet, Background = Theme.Bg, CornerRadius = new CornerRadius(14), BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = high ? VerticalAlignment.Top : VerticalAlignment.Center, Margin = new Thickness(0, high ? 48 : 0, 0, 0),
        };
        card.KeyDown += (_, e) => { if (e.Key == VirtualKey.Escape) { close(); e.Handled = true; } };
        return Ui.Z(veil, card);
    }
}

/// What a way to start will do, before it starts: what the agent reads, what you get, and Start. Find something asks
/// how long; Size up a place asks which place, so the agent does not spend a turn asking.
public sealed class StartSheet(ToolGuide.Workflow flow) : View
{
    static AppState App => Dighouse.App.State;
    int minutes = 60;
    string place = "";

    /// Under half an hour a session ends before its first sweep is looked at.
    static readonly int[] Lengths = [30, 60, 120, 240, 300, 480];

    /// What happens, a line each: who does it and what.
    (string who, string does)[] Steps => flow.Id switch
    {
        "timed-research" =>
        [
            ("The agent", "picks a region with open lidar and little on record."),
            ("The agent", "searches it area by area and checks every find, until the time is up."),
            ("A second model", "gives its opinion on the finds a person will see."),
            ("You", "decide what each find is. Nothing is called new."),
        ],
        "research" =>
        [
            ("The agent", "reads the open archives and the catalog of surveys."),
            ("The agent", "proposes three searches, each with the closest published study."),
            ("You", "pick one. No project is made before that."),
        ],
        "surveys" =>
        [
            ("The agent", "reads the catalog of lidar surveys that archaeologists flew and shared."),
            ("You", "get a list: where each survey is, whether it needs an account, and what a search there could add."),
        ],
        "place" =>
        [
            ("You", "name a place."),
            ("The agent", "says which open lidar covers it and which sites are already recorded there. No project is made."),
        ],
        _ => flow.Steps.Select(s => (s.Who, s.Does)).ToArray(),
    };

    bool AsksPlace => flow.Id == "place";
    string Named => place.Trim();

    void Start()
    {
        if (flow.Id == "timed-research") { App.StartTimedResearch(minutes); return; }
        if (AsksPlace && Named.Length < 3) return;
        App.Previewing = null;
        if (AsksPlace) App.AskGeneral($"Which open lidar covers {Named}, and which sites are already recorded there?");
        else App.Run(flow);
    }

    protected override UIElement Build()
    {
        var parts = new List<UIElement?>
        {
            Ui.H(12, Pieces.IconTile(flow.Icon, 36, StartChoices.Tints.GetValueOrDefault(flow.Id) ?? "tan"), Ui.Text(flow.Title, 19, Ui.Semibold)),
        };
        var steps = Steps.Select((step, index) =>
        {
            var number = Ui.Box(Ui.Text($"{index + 1}", 11.5, Ui.Bold, Theme.Tan).Centre().Middle(), Theme.Brush("tan", 0.14), 10).Size(20, 20).Top();
            var words = Ui.Text("", 13.5, color: Theme.Dim, wrap: true);
            words.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = step.who, FontWeight = Ui.Semibold, Foreground = Theme.Text });
            words.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = " " + step.does });
            return (UIElement)Ui.H(10, VerticalAlignment.Top, number, words.Fill());
        }).ToArray();
        parts.Add(Ui.V(8, steps));
        var start = new PrimaryButton("Start", action: Start) { IsEnabled = !AsksPlace || Named.Length >= 3 };
        var hint = Ui.Text(flow.Id == "timed-research" ? "Starts at once in a project of its own. Stop it at any time."
            : AsksPlace && Named.Length < 3 ? "Type a place, and Start lights up." : "Starts a chat, and the agent begins at once. Stop it at any time.", 12.5, color: Theme.Faint, wrap: true);
        if (flow.Id == "timed-research")
        {
            var lengths = Segmented.Make(Lengths.Select(n => (n, n < 60 ? $"{n} min" : n == 60 ? "1 hour" : $"{n / 60} hours")), minutes, picked => { minutes = picked; Later(); }, compact: true);
            parts.Add(Ui.V(8, Ui.Text("How long", 13, Ui.Semibold), lengths.Named("How long")));
        }
        if (AsksPlace)
        {
            var field = Pieces.Field("A place, such as Newark Earthworks, Ohio");
            field.Text = place;
            field.TextChanged += (_, _) =>
            {
                place = field.Text;
                start.IsEnabled = Named.Length >= 3;
                hint.Text = Named.Length < 3 ? "Type a place, and Start lights up." : "Starts a chat, and the agent begins at once. Stop it at any time.";
            };
            field.KeyDown += (_, e) => { if (e.Key == VirtualKey.Enter) { Start(); e.Handled = true; } };
            field.Loaded += (_, _) => field.Focus(FocusState.Programmatic);
            parts.Add(field);
        }
        parts.Add(Pieces.Hairline());
        parts.Add(Ui.H(10, hint.Fill(), new SecondaryButton("Cancel", action: () => App.Previewing = null), start));
        return Ui.V(16, parts.ToArray()).Margin(24).Size(width: 520);
    }
}
