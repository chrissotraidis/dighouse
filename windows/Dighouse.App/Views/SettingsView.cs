using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Dighouse;

/// Settings: its parts down the left, and one part at a time beside them. Account and models and How it looks are
/// built; the other parts say they are still to come in Dighouse for Windows.
public sealed class SettingsPage : View
{
    static AppState App => Dighouse.App.State;
    bool wide = true;

    public SettingsPage()
    {
        SizeChanged += (_, e) =>
        {
            var now = e.NewSize.Width >= 720;
            if (now != wide) { wide = now; Later(); }
        };
    }

    static string Icon(SettingsSection section) => section switch
    {
        SettingsSection.Account => "person.crop.circle", SettingsSection.Data => "lock", SettingsSection.Look => "paintpalette",
        SettingsSection.Tools => "wrench.and.screwdriver", SettingsSection.Runs => "arrow.triangle.2.circlepath", _ => "info.circle",
    };

    /// One sentence under the title, saying what the part is for.
    static string About(SettingsSection section) => section switch
    {
        SettingsSection.Account => "Your ChatGPT and Claude accounts, and the models that search and check.",
        SettingsSection.Data => "Where your work is kept, the space it takes, what leaves this PC, and free keys.",
        SettingsSection.Look => "Colours, text size, and how a project opens.",
        SettingsSection.Tools => "What the agent can do by itself, and the other apps it can reach.",
        SettingsSection.Runs => "What happens when you ask for something, and the models you can use.",
        _ => "The version, new versions, and help.",
    };

    protected override UIElement Build()
    {
        Watch(App, nameof(AppState.SettingsSection));
        var section = App.SettingsSection;
        var parts = new List<UIElement?>();
        if (!wide)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            foreach (var s in SettingsSections.All) row.Children.Add(new SecondaryButton(s.Title(), action: () => App.SettingsSection = s) { Opacity = s == section ? 1 : 0.7 });
            parts.Add(new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Enabled });
        }
        parts.Add(Ui.H(14, Pieces.IconTile(Icon(section), 42), Ui.V(2, Ui.Text(section.Title(), 22, Ui.Bold), Ui.Text(About(section), 13.5, color: Theme.Dim, wrap: true)).Fill()).Margin(0, 0, 0, 4));
        parts.Add(section switch
        {
            SettingsSection.Account => new AccountSettings(),
            SettingsSection.Look => new LookSettings(),
            _ => Pieces.Panel(Pieces.EmptyLine("dig.trowel", "This part of Settings is not built in Dighouse for Windows yet. The Mac has it, and the Windows loop builds it next (W5)."), 14),
        });
        // One column in the middle of the page, as on Home and in the Toolbox.
        var page = Ui.Scroll(Ui.V(20, parts.ToArray()).Margin(32, 24, 32, 48).MaxWidth(760));
        if (!wide) return new Border { Background = Theme.Bg, Child = page };
        var list = Ui.V(2, SettingsSections.All.Select(s => (UIElement)new RowButton(Ui.H(10, Glyph.Make(Icon(s), 13.5 * Theme.Scale).Size(width: 20), Ui.Text(s.Title(), 13.5)), s == section,
            () => App.SettingsSection = s).Named(s.Title())).ToArray()).Top().Margin(12).Size(width: 210);
        return new Border { Background = Theme.Bg, Child = Ui.H(0, VerticalAlignment.Stretch, list, Pieces.Hairline(vertical: true), page.Fill()) };
    }

    /// A heading over a group of settings, with how the group stands at its right.
    public static UIElement GroupTitle(string text, UIElement? trailing = null) => Ui.H(10, Ui.Text(text, 15, Ui.Semibold), Ui.Spacer(8), trailing).Margin(0, 6, 0, 0);

    /// How a part stands, as a dot and a few words: green for ready, amber for a problem, grey while waiting.
    public static UIElement StatusWord(bool? ok, string text) =>
        Ui.H(6, new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5), Background = ok == true ? Theme.Green : ok == false ? Theme.Amber : Theme.Faint },
            Ui.Text(text, 12.5, color: ok == false ? Theme.Amber : Theme.Dim, lines: 1));

    public static UIElement Row(string title, string note, UIElement? content) =>
        Ui.H(16, Ui.V(4, Ui.Text(title, 13.5, Ui.Medium), note.Length > 0 ? Ui.Text(note, 12.5, color: Theme.Dim, wrap: true) : null).Fill(), content).Margin(14, 10);
}

/// Colours and text size.
public sealed class LookSettings : View
{
    static AppState App => Dighouse.App.State;

    protected override UIElement Build()
    {
        Watch(App, nameof(AppState.Look), nameof(AppState.TextSize));
        var looks = Looks.All.Select(look =>
        {
            var chosen = App.Look == look.Name();
            var swatch = Ui.H(4, Dot(look, "bg"), Dot(look, "tan"), Dot(look, "accent"));
            var card = new SurfaceButton(Ui.V(8, swatch.Left(), Ui.V(2, Ui.Text(look.Name(), 14, Ui.Semibold), Ui.Text(look.Note(), 12.5, color: Theme.Dim))).Margin(14),
                                         action: () => App.Look = look.Name()) { Chosen = chosen };
            return (UIElement)card.Named(look.Name() + (chosen ? ", chosen" : "")).Fill();
        }).ToArray();
        var sizes = TextSize.All.Select(size => (UIElement)(App.TextSize == size.id
            ? new PrimaryButton(size.name, action: () => { })
            : new SecondaryButton(size.name, action: () => App.TextSize = size.id))).ToArray();
        return Ui.V(24,
            Pieces.PageSection("Look", "Three looks. Earth is the app icon's own colours.", Ui.H(10, VerticalAlignment.Stretch, looks)),
            Pieces.PageSection("Text size", "Ctrl and + or − step through the same five sizes.", Ui.H(8, sizes).Left()));
    }

    static UIElement Dot(Look look, string colour)
    {
        var found = Theme.ColourIn(look, colour);
        return new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 18, Height = 18, Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(found), Stroke = Theme.Line, StrokeThickness = 1 };
    }
}

/// Who is signed in, the name that signs decisions, the model that searches, and the model that gives second opinions.
public sealed class AccountSettings : View
{
    static AppState App => Dighouse.App.State;
    bool signingIn;
    string? signInProblem;

    static bool WithKey => App.Engine.Account == "an OpenAI API key";

    /// Plain warnings about the two choices, or none when they are sound.
    static List<string> Warnings()
    {
        var warnings = new List<string>();
        if (App.ModelNotice is { } notice) warnings.Add(notice);
        if (App.Model is { ReadsImages: false } m) warnings.Add($"{m.Name} cannot read images, so it cannot look at tiles. Choose a model that reads images.");
        if (App.SecondModelID is null) warnings.Add("No second opinion model is chosen, so finds cannot get an independent second opinion.");
        if (App.RefusedSecondModel is { } refusal && App.SecondOpinionModels.Count == 0) warnings.Add($"{App.SecondModelName} refused the last second opinion: {RecordsView.ShortReason(refusal)} Choose another model.");
        if (App.SecondModelID is not null && App.SecondModelID == App.Model?.Id) warnings.Add("The second opinion uses the same model as the agent. A different model gives a truly independent opinion.");
        return warnings;
    }

    /// Whose account a second opinion runs on, as one sentence.
    static string OpinionCost()
    {
        if (App.SecondModelID is not { } id) return "";
        if (ModelInfo.ViaClaudeCode(id)) return "It runs on your Claude account, through Claude Code.";
        if (AppState.OnThisAccount(id)) return WithKey ? "It is billed to your API key." : $"It runs on your ChatGPT plan, and waits while under {AppState.OpinionFloor}% is left.";
        return $"It runs on the {id.Split('/')[0]} account, through OpenCodex.";
    }

    /// "codex-cli 0.171.0-alpha.2" as "0.171.0".
    public static string Version(string text) => text.Split(' ').LastOrDefault()?.Split('-').FirstOrDefault() ?? text;

    protected override UIElement Build()
    {
        var (engine, setup, chat) = (App.Engine, App.Setup, App.Chat);
        Watch(App, nameof(AppState.ModelID), nameof(AppState.SecondModelID), nameof(AppState.Effort), nameof(AppState.ModelNotice), nameof(AppState.Starting), nameof(AppState.OpinionsWaiting),
              nameof(AppState.SecondModelRefusal));
        Watch(engine, nameof(Engine.Ready), nameof(Engine.Account), nameof(Engine.Models), nameof(Engine.Problem), nameof(Engine.Plan));
        Watch(chat, nameof(ChatModel.UsageLeft));
        var parts = new List<UIElement?>();
        if (Warnings() is { Count: > 0 } warnings)
        {
            parts.Add(Ui.Box(Ui.V(6, warnings.Select(w => (UIElement)Ui.H(6, VerticalAlignment.Top, Glyph.Make("exclamationmark.triangle", 12.5 * Theme.Scale, color: Theme.Amber),
                Ui.Text(w, 12.5, color: Theme.Amber, wrap: true).Fill())).ToArray()), Theme.Brush("amber", 0.08), 10, new Thickness(12)));
        }
        parts.Add(SettingsPage.GroupTitle("Your accounts", Ui.Text("Use either, or both", 12.5, color: Theme.Faint)));
        parts.Add(Account());
        parts.Add(Ui.Text("The search inside Dighouse runs through Codex, so it needs ChatGPT, an OpenAI key, or a router such as OpenCodex. With Claude alone, search from Claude Code and decide the finds here.",
                          12.5, color: Theme.Faint, wrap: true));
        var name = Pieces.Field("Name", 13);
        name.Text = App.UserName;
        name.Width = 220;
        name.LostFocus += (_, _) => App.UserName = name.Text.Trim();
        parts.Add(Pieces.Panel(SettingsPage.Row("Your name", "Signs your decisions.", name)));

        parts.Add(SettingsPage.GroupTitle("The search", Ui.H(10,
            SettingsPage.StatusWord(engine.Ready ? true : App.Starting ? null : false, engine.Ready ? $"Codex {Version(setup.CodexVersion)} is running" : App.Starting ? "Starting"
                : engine.Problem ?? (setup.Codex is null ? "Codex is not on this PC" : "The engine is not running")),
            !engine.Ready && !App.Starting && setup.Codex is not null ? new SecondaryButton("Restart", action: () => _ = App.Boot()) : null)));
        parts.Add(Pieces.Panel(Ui.V(0,
            SettingsPage.Row("Model", "Runs the search and looks at every tile, so it must read images.",
                ModelPicker.Pill(App.ModelName, engine.Models, App.Model?.Id, m => { App.ModelID = m.Id; App.ModelNotice = null; })),
            Pieces.Hairline(), EffortRow())));

        parts.Add(SettingsPage.GroupTitle("Second opinions", SettingsPage.StatusWord(App.SecondModelID is null ? false : App.OpinionsWaiting is null ? true : null,
            App.SecondModelID is null ? "No model chosen" : App.OpinionsWaiting is null ? "Asked about finds a person will see" : "Waiting until usage resets")));
        parts.Add(Pieces.Panel(SettingsPage.Row("Model", string.Join(" ", new[] { "Sees each find on its own, without the agent's verdict.", OpinionCost() }.Where(s => s.Length > 0)),
            ModelPicker.Pill(App.SecondModelName, App.OpinionChoices, App.SecondModelID, m => { App.SecondModelID = m.Id; App.ModelNotice = null; }))));

        parts.Add(Ui.Text(setup.OcxRunning || engine.Models.Any(m => m.Id.Contains('/'))
            ? $"{engine.Models.Count} models, from your Codex sign-in and the OpenCodex router on this PC. The start of each name is the account it runs through."
            : $"{engine.Models.Count} models, from your Codex sign-in. The OpenCodex router, if you want it, adds models from other makers. Dighouse does not need it.", 12.5, color: Theme.Faint, wrap: true));
        return Ui.V(14, parts.ToArray());
    }

    /// Who is signed in, said plainly, with the plan and how much of it is left as a dial.
    UIElement Account()
    {
        var (engine, setup, chat) = (App.Engine, App.Setup, App.Chat);
        var mark = Ui.Box(Glyph.Make(WithKey ? "key" : "bubble.left.and.text.bubble.right", 16 * Theme.Scale, medium: true, Theme.Tan).Centre().Middle(), Theme.Brush("tan", 0.13), 21).Size(42, 42);
        UIElement who = engine.Account is { } account
            ? Ui.H(6, Glyph.Make("checkmark.seal.fill", 12.5 * Theme.Scale, color: Theme.Green), Ui.Text(WithKey ? "Signed in with a key" : $"Signed in as {account}", 12.5, Ui.Medium, Theme.Green)).Left()
            : Ui.Text("Not signed in", 12.5, Ui.Medium, Theme.Faint);
        var about = signInProblem ?? (engine.Account is not null
            ? WithKey ? "Runs the search and second opinions. Each request is billed to the key, and Dighouse keeps no copy of it."
                      : "Runs the search and second opinions. You signed in to Codex in your browser, and Dighouse never sees your password."
            : setup.Codex is null ? "The search runs on Codex, OpenAI's free engine. The welcome guide installs it."
            : "Sign in with a ChatGPT account, in your browser, or use an OpenAI API key.");
        var words = Ui.V(2, Ui.Text(WithKey ? "OpenAI API key" : "ChatGPT", 15, Ui.Semibold), who, Ui.Text(about, 12.5, color: signInProblem is null ? Theme.Dim : Theme.Amber, wrap: true)).Fill();
        var right = new List<UIElement?>();
        if (engine.Account is not null)
        {
            right.Add(Pieces.Badge(WithKey ? "Pay as you go" : engine.Plan is { Length: > 0 } plan ? $"ChatGPT {char.ToUpper(plan[0]) + plan[1..]}" : "ChatGPT", "tan"));
            if (!WithKey && chat.UsageLeft is { } left)
            {
                right.Add(Ui.V(2, HorizontalAlignment.Center, UsageDial.Make(left, 46, number: true), Ui.Text("left", 11, color: Theme.Faint))
                    .Tip($"{left}% of your plan's usage is left. Searches and second opinions on this account draw on it, and second opinions wait while under {AppState.OpinionFloor}% is left."));
            }
        }
        else if (setup.Codex is null) right.Add(new SecondaryButton("Welcome guide", action: () => App.ShowWelcome = true));
        else if (signingIn) right.Add(new DigIndicator());
        else
        {
            right.Add(new PrimaryButton("Sign in with ChatGPT", action: async () =>
            {
                (signingIn, signInProblem) = (true, null);
                Later();
                try { await engine.SignIn(); await App.Boot(); } catch (EngineError error) { signInProblem = error.Message; }
                signingIn = false;
                Later();
            }) { IsEnabled = engine.Running });
        }
        var row = Ui.H(14, [mark, words, .. right]).Margin(14);
        var key = engine.Account is null && setup.Codex is not null && engine.Running && !signingIn ? new APIKeySignIn().Margin(70, 0, 14, 12) : null;   // aligns under the name
        return Pieces.Panel(Ui.V(0, row, key));
    }

    /// How long the model thinks. The steps, what each is for and the default all come from the model list.
    static UIElement EffortRow()
    {
        if (App.Model is not { } model || App.ActiveEffort is not { } effort)
            return SettingsPage.Row("Thinking effort", $"{App.ModelName} has no effort steps in the model list.", null);
        var steps = Segmented.Make(model.Efforts.Select(e => (e, EffortWords.Label(e))), effort, chosen => App.Effort = chosen, compact: true).Named("Thinking effort");
        return Ui.V(6, Ui.H(16, Ui.Text("Thinking effort", 13.5, Ui.Medium), Ui.Spacer(8), steps), Ui.Text(EffortWords.Note(effort, model), 12.5, color: Theme.Dim, wrap: true)).Margin(14);
    }
}
