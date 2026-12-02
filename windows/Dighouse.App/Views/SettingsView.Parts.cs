using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Shapes;

namespace Dighouse;

/// Claude, beside ChatGPT: what a Claude plan does here, and one press for each. Second opinions run on the Claude plan
/// through Claude Code, and Claude Code can run a whole search itself with Dighouse's tools.
public sealed class ClaudeAccount : View
{
    static AppState App => Dighouse.App.State;
    bool? connected;
    bool busy, asked;
    string? problem;

    bool GivesOpinions => App.SecondModelID is { } id && ModelInfo.ViaClaudeCode(id);

    protected override UIElement Build()
    {
        var (setup, engine) = (App.Setup, App.Engine);
        Watch(App, nameof(AppState.SecondModelID), nameof(AppState.ModelID));
        Watch(setup, nameof(Setup.Claude), nameof(Setup.ToolsReady));
        if (!asked && setup.Claude is { } found) { asked = true; _ = Read(found); }
        // Claude models a router on this PC lists, which can run the search here.
        var routed = engine.Models.Where(m => m.ReadsImages && (m.Id + " " + m.Name).Contains("claude", StringComparison.OrdinalIgnoreCase)).ToList();
        var mark = Ui.Box(Glyph.Make("asterisk", 17 * Theme.Scale, medium: true, Theme.Tan).Centre().Middle(), Theme.Brush("tan", 0.13), 21).Size(42, 42);
        var here = setup.Claude is not null;
        var who = here ? Ui.H(6, Glyph.Make("checkmark.seal.fill", 12.5 * Theme.Scale, color: Theme.Green), Ui.Text("Claude Code is on this PC", 12.5, Ui.Medium, Theme.Green)).Left()
            : (UIElement)Ui.Text("Claude Code is not on this PC", 12.5, Ui.Medium, Theme.Faint);
        var words = Ui.V(2, Ui.Text("Claude", 15, Ui.Semibold), who,
            Ui.Text(here ? "Runs second opinions, and whole searches from Claude Code, on your Claude plan."
                : "With Claude Code on this PC, a Claude plan runs second opinions, and whole searches from Claude Code.", 12.5, color: Theme.Dim, wrap: true)).Fill();
        UIElement? right = !here ? new SecondaryButton("Get Claude Code", "arrow.up.right", action: () => Dighouse.App.OpenPage("https://docs.claude.com/en/docs/claude-code/setup"))
            : setup.ClaudeVersion.Split(' ').FirstOrDefault() is { Length: > 0 } version ? Pieces.Badge($"Claude Code {version}", "tan") : null;
        var rows = new List<UIElement?> { Ui.H(14, mark, words, right).Margin(14) };
        if (setup.Claude is { } claude)
        {
            rows.Add(Pieces.Hairline());
            rows.Add(SettingsPage.Row("Second opinions", GivesOpinions ? $"{App.SecondModelName} gives an opinion on each find a person will see."
                : $"Claude Sonnet gives an opinion on each find a person will see, in place of {App.SecondModelName}.",
                GivesOpinions ? SettingsPage.StatusWord(true, "In use") : new SecondaryButton("Use Claude", action: () => { App.SecondModelID = ModelInfo.ClaudeCode[0].Id; App.ModelNotice = null; })));
            if (setup.ToolsReady)
            {
                rows.Add(Pieces.Hairline());
                rows.Add(SettingsPage.Row("Search from Claude Code", problem ?? (connected == true
                        ? "Claude Code has Dighouse's tools and search guide. Ask it to search a place, and the project appears here."
                        : "Gives Claude Code Dighouse's tools and search guide. The projects it makes appear here."),
                    busy || connected is null ? new DigIndicator()
                        : connected == true ? new SecondaryButton("Remove", action: () => _ = Change(claude, false)).Named("Remove from Claude Code")
                        : new SecondaryButton("Add to Claude Code", action: () => _ = Change(claude, true))));
            }
            if (routed.Count > 0)
            {
                rows.Add(Pieces.Hairline());
                rows.Add(SettingsPage.Row("The search in Dighouse", $"OpenCodex on this PC lists {routed.Count} Claude model{(routed.Count == 1 ? "" : "s")}. Choose one under The search, below.",
                    routed.Any(m => m.Id == App.Model?.Id) ? SettingsPage.StatusWord(true, "In use") : null));
            }
        }
        return Pieces.Panel(Ui.V(0, rows.ToArray()));
    }

    async Task Read(string claude)
    {
        connected = await ClaudeCode.Connected(claude);
        Later();
    }

    async Task Change(string claude, bool add)
    {
        busy = true;
        Later();
        problem = add ? await ClaudeCode.Connect(claude, App.Setup.ToolsBinary, App.Setup.Skill) : await ClaudeCode.Disconnect(claude);
        connected = await ClaudeCode.Connected(claude);
        App.SearchesFromClaude = connected == true;
        busy = false;
        Later();
    }
}

/// The second-opinion models in the order they are asked, each with a check that sends it one lidar picture.
public sealed class SecondOrder : View
{
    static AppState App => Dighouse.App.State;

    protected override UIElement Build()
    {
        Watch(App, nameof(AppState.SecondModelID), nameof(AppState.ModelCheck), nameof(AppState.SecondFailed));
        Watch(App.Engine, nameof(Engine.Models));
        var choices = App.OpinionChoices;
        // The chosen model, then the defaults this PC offers (the same model is listed once whichever way it is reached).
        var ids = new List<string>();
        foreach (var id in new[] { App.SecondModelID }.OfType<string>().Concat(ModelInfo.SecondOpinionOrder.Where(id => choices.Any(c => c.Id == id))))
            if (!ids.Any(x => x == id || x.Split('/')[^1] == id.Split('/')[^1])) ids.Add(id);
        var rows = new List<UIElement?>
        {
            Ui.V(4, Ui.Text(ids.Count > 1 ? "Asked in this order" : "Check that it answers", 13.5, Ui.Medium),
                Ui.Text("Check sends one lidar picture and shows the reply. GPT-6 Luna costs least; Claude Sonnet found more known features in a test (19 of 24, against 9).", 12.5, color: Theme.Dim, wrap: true)),
        };
        foreach (var (id, i) in ids.Select((id, i) => (id, i)))
        {
            var model = choices.FirstOrDefault(c => c.Id == id);
            UIElement? note = model is null ? Ui.Text("Not offered by the router on this PC.", 12, color: Theme.Faint)
                : App.ModelCheck.TryGetValue(id, out var check) ? Ui.Text(check.text, 12, color: check.ok ? Theme.Dim : Theme.Amber, wrap: true)
                : App.SecondFailed.TryGetValue(id, out var failed) ? Ui.Text("Did not answer last time: " + AppState.ShortReason(failed), 12, color: Theme.Amber, wrap: true) : null;
            var number = Ui.Box(Ui.Text($"{i + 1}", 11.5, Ui.Bold, Theme.Dim).Centre().Middle(), Theme.Ink(0.08), 10).Size(20, 20);
            rows.Add(Ui.H(10, number, Ui.V(2, Ui.Text(model?.Name ?? id, 13), note).Fill(),
                model is null ? null : new SecondaryButton("Check", action: () => App.CheckModel(id)) { IsEnabled = App.ModelCheck.GetValueOrDefault(id).text != "Asking…" }
                    .Tip("Sends the model one lidar picture and shows what it says.").Named($"Check {model.Name}")));
        }
        return Ui.V(10, rows.ToArray()).Margin(14);
    }
}

/// A switch, on or off, in the look's colours.
public sealed class Switch : Pressable
{
    readonly bool on;

    public Switch(bool on, Action<bool> set, string name)
    {
        this.on = on;
        Content = Ui.Box(new Ellipse { Width = 12, Height = 12, Fill = on ? Theme.Black(0.8) : Theme.Dim, HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left },
            on ? Theme.Accent : Theme.Ink(0.15), 9, new Thickness(3)).Size(32, 18);
        this.Named(on ? $"{name}, on" : $"{name}, off");
        On(() => set(!on));
    }

    protected override void Show() => Opacity = IsEnabled ? Hovering ? 0.9 : 1 : 0.4;
}

/// What Dighouse keeps on disk, part by part: what each part is, how much it takes, and a way to clear what can be
/// fetched again. The projects unfold into a list, largest first.
public sealed class StorageSettings : View
{
    static AppState App => Dighouse.App.State;
    DiskUse? use;
    /// The part, or the project's folder, a person is about to clear.
    string? asking;
    string note = "";
    bool listing, all, measuring;

    /// The downloads kept outside the projects: what a person would call each, what it is, and its colour.
    static readonly (string id, string title, string about, string colour)[] Kept =
    [
        ("loose", "Raw points no project holds", "Kept in case a search returns to the same ground.", "amber"),
        ("files", "Lidar files as downloaded", "Kept so the same file is not downloaded twice.", "water"),
        ("national", "National ground models", "Map sheets from national services, kept for the next search nearby.", "violet"),
        ("quicklook", "Quick looks", "The pictures behind What is this?", "rose"),
    ];

    static long Bytes(string id, DiskUse use) => id == "loose" ? use.Loose : use.Kept.GetValueOrDefault(id);

    void Measure()
    {
        if (measuring) return;
        measuring = true;
        var roots = App.Store.Projects.Select(p => p.Path).ToList();
        _ = Task.Run(() => DiskUse.Measure(roots)).ContinueWith(t => DispatcherQueue.TryEnqueue(() => { use = t.Result; measuring = false; Later(); }), TaskScheduler.Default);
    }

    protected override UIElement Build()
    {
        Watch(App.Chat, nameof(ChatModel.Live), nameof(ChatModel.Goals));
        if (use is null) Measure();
        var head = SettingsPage.GroupTitle("Space used", use is { } u ? Ui.Text(DiskUse.Words(u.Projects + u.Cache) + " in all", 12.5, color: Theme.Faint)
            : Ui.H(6, new DigIndicator(12), Ui.Text("Measuring", 12.5, color: Theme.Faint)));
        if (use is not { } m) return head;
        var rows = new List<UIElement?> { Bar(m).Margin(14, 14, 14, 6) };
        rows.Add(Part("tan", "Projects", $"{m.ByProject.Count} folders: the ground, the pictures, the finds and your decisions.", m.Projects,
            new SecondaryButton(listing ? "Hide the list" : "List them", action: () => { listing = !listing; Later(); })));
        if (listing) rows.Add(Projects(m));
        foreach (var kind in Kept)
        {
            var size = Bytes(kind.id, m);
            rows.Add(Pieces.Hairline());
            rows.Add(Part(kind.colour, kind.title, kind.about, size,
                size > 0 ? new SecondaryButton("Clear", action: () => { asking = kind.id; Later(); }) { IsEnabled = !App.Working && asking != kind.id }.Named($"Clear {kind.title}") : null));
            if (asking == kind.id) rows.Add(Confirm($"Remove {DiskUse.Words(size)}? A search that needs any of it downloads it again.", "Remove", () => Clear(kind.id, m)));
        }
        rows.Add(Pieces.Hairline());
        rows.Add(Part("faint", "Catalogs and scores", "Lists of surveys and known sites, and the blind tests' scores. Small, and kept.", m.Kept.GetValueOrDefault("other"), null));
        var parts = new List<UIElement?> { head, Pieces.Panel(Ui.V(0, rows.ToArray())) };
        if (App.Working) parts.Add(Ui.Text("A search is running, so downloads cannot be cleared until it ends.", 12.5, color: Theme.Faint, wrap: true));
        else if (note.Length > 0) parts.Add(Ui.H(6, Glyph.Make("checkmark.circle.fill", 12.5 * Theme.Scale, color: Theme.Green), Ui.Text(note, 12.5, color: Theme.Green, wrap: true)).Left());
        return Ui.V(14, parts.ToArray());
    }

    /// The whole of it as one bar, a colour for each part.
    static FrameworkElement Bar(DiskUse use)
    {
        var total = Math.Max(use.Projects + use.Cache, 1);
        var bar = new Grid { Height = 8, ColumnSpacing = 2 };
        foreach (var (colour, size) in new[] { ("tan", use.Projects) }.Concat(Kept.Select(k => (k.colour, Bytes(k.id, use)))).Where(p => p.Item2 > 0))
        {
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(size, total / 200.0), GridUnitType.Star) });
            var piece = new Rectangle { Fill = Theme.Brush(colour, 0.85), RadiusX = 3, RadiusY = 3 };
            Grid.SetColumn(piece, bar.ColumnDefinitions.Count - 1);
            bar.Children.Add(piece);
        }
        // What is not used by anything shows as the rest of the bar, so a small total stays small.
        return bar;
    }

    static UIElement Part(string colour, string title, string about, long size, UIElement? action) =>
        Ui.H(12, new Rectangle { Width = 10, Height = 10, RadiusX = 3, RadiusY = 3, Fill = Theme.Brush(colour, 0.85) },
            Ui.V(2, Ui.Text(title, 13.5, Ui.Medium), Ui.Text(about, 12.5, color: Theme.Dim, wrap: true)).Fill(),
            Ui.Text(size > 0 ? DiskUse.Words(size) : "Nothing", 13, Ui.Medium, size > 0 ? Theme.Text : Theme.Faint), action).Margin(14, 8);

    /// Each project with what it takes, largest first: eight, then all of them.
    UIElement Projects(DiskUse use)
    {
        var shown = all ? use.ByProject : use.ByProject.Take(8).ToList();
        var largest = Math.Max(use.ByProject.FirstOrDefault().bytes, 1);
        var rows = new List<UIElement?>();
        foreach (var item in shown)
        {
            var project = App.Store.Projects.FirstOrDefault(p => p.Path == item.path);
            var name = project?.Name ?? System.IO.Path.GetFileName(item.path);
            rows.Add(Ui.H(10, Ui.V(4, Ui.Text(name, 13, wrap: true), new Rectangle { Height = 3, Width = Math.Max(3, 180.0 * item.bytes / largest), RadiusX = 1.5, RadiusY = 1.5, Fill = Theme.Brush("tan", 0.6), HorizontalAlignment = HorizontalAlignment.Left }).Fill(),
                Ui.Text(DiskUse.Words(item.bytes), 12.5, color: Theme.Dim),
                new SecondaryButton("Show", action: () => Dighouse.App.Reveal(item.path)).Tip("Show the project's folder in File Explorer").Named($"Show {name}"),
                new SecondaryButton("Recycle…", action: () => { asking = item.path; Later(); }) { IsEnabled = asking != item.path }.Named($"Recycle {name}")).Margin(0, 6));
            if (asking == item.path && project is not null)
                rows.Add(Confirm($"Move {project.Name} to the Recycle Bin? Its finds and your decisions go with it. Emptying the Recycle Bin frees the space.", "Move to the Recycle Bin", () => Recycle(project)));
        }
        if (!all && use.ByProject.Count > shown.Count) rows.Add(new PlainButton($"Show all {use.ByProject.Count}", 12.5, Theme.Tan, () => { all = true; Later(); }).Left().Margin(0, 6));
        return Ui.V(0, rows.ToArray()).Margin(36, 0, 14, 8);   // aligns under the part's name
    }

    UIElement Confirm(string question, string action, Action run) =>
        Ui.Box(Ui.H(8, Ui.Text(question, 12.5, wrap: true).Fill(), new SecondaryButton("Cancel", action: () => { asking = null; Later(); }), new SecondaryButton(action, action: run)).Margin(14, 8), Theme.Brush("amber", 0.08));

    void Clear(string id, DiskUse use)
    {
        asking = null;
        var files = use.LooseFiles;
        _ = Task.Run(() => id == "loose" ? DiskUse.Free(files) : DiskUse.Clear(id)).ContinueWith(t => DispatcherQueue.TryEnqueue(() =>
        {
            note = $"Freed {DiskUse.Words(t.Result)}.";
            Measure();
        }), TaskScheduler.Default);
        Later();
    }

    /// Move a project's folder to the Recycle Bin and take it off the list. The Mac moves it to the Trash. Raw points it
    /// shared with the downloads are then held by no project, and show under that part.
    void Recycle(ProjectRef project)
    {
        asking = null;
        if (App.Store.Current?.Path == project.Path) App.GoHome();
        try
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(project.Path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            App.Store.Remove(project);
            note = $"{project.Name} is in the Recycle Bin.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException) { note = $"{project.Name} could not be moved: {e.Message}"; }
        Measure();
        Later();
    }
}

/// Accounts some open data services ask for. Denmark's ground model needs a free token from Dataforsyningen; OpenAlex,
/// where the literature is searched, shares a small daily budget among everyone without a key.
public static class OpenDataKeys
{
    public static UIElement Make() => Pieces.Panel(Ui.V(0,
        new KeyRow("dataforsyningen", "Dataforsyningen", "Denmark's ground model", "token", "Get a token",
            "Dataforsyningen gives a token with a free account. Without it, Denmark cannot be searched.", "https://confluence.kds.dk/display/MYD/Log%2Bind%2Bog%2BToken"),
        Pieces.Hairline(),
        new KeyRow("openalex", "OpenAlex", "Books and papers (OpenAlex)", "key", "Get a key",
            "Without a key, your network shares about 100 literature searches a day, then Crossref is used. Asking for a key sends OpenAlex your email address.",
            "https://help.openalex.org/api/authentication/")));
}

/// One key on one line: whether it is added, where to get one, and Add. The box to paste into shows only while adding,
/// and Save asks the key's own service whether it takes it before keeping it.
public sealed class KeyRow(string name, string service, string title, string field, string get, string note, string link) : View
{
    bool adding, checking;
    string value = "";
    /// What the service said about the last key pasted, and whether that was a refusal.
    (string text, bool bad)? said;

    protected override UIElement Build()
    {
        var saved = Keys.Read(name).Length > 0;
        var state = saved ? Ui.H(4, Glyph.Make("checkmark.circle.fill", 12 * Theme.Scale, color: Theme.Green), Ui.Text("Added", 12, Ui.Medium, Theme.Green))
            : (UIElement)Ui.Text("Not added", 12, color: Theme.Faint);
        var right = new List<UIElement?>();
        if (saved && !adding)
        {
            right.Add(new SecondaryButton("Replace", action: () => { (value, said, adding) = ("", null, true); Later(); }).Named($"Replace the {field} for {title}"));
            right.Add(new SecondaryButton("Remove", action: () => { Keys.Write(name, ""); said = null; Later(); }).Tip($"Takes the {field} off this PC.").Named($"Remove the {field} for {title}"));
        }
        else if (!adding) right.Add(new SecondaryButton("Add", action: () => { said = null; adding = true; Later(); }).Named($"Add the {field} for {title}"));
        var parts = new List<UIElement?> { Ui.H(12, Ui.V(2, Ui.H(8, Ui.Text(title, 13.5, Ui.Medium), state).Left(), Ui.Text(note, 12.5, color: Theme.Dim, wrap: true)).Fill(), Ui.H(8, right.ToArray())) };
        if (adding)
        {
            // The two steps side by side: get it from the service, then paste it.
            var box = new PasswordBox { PlaceholderText = $"2. Paste the {field} here", Password = value, Width = 300, FontSize = 13 * Theme.Scale };
            var save = new PrimaryButton("Save", action: () => _ = Save()) { IsEnabled = value.Trim().Length > 0 };
            box.PasswordChanged += (_, _) => { value = box.Password; save.IsEnabled = value.Trim().Length > 0; };
            box.KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; _ = Save(); } };
            parts.Add(Ui.H(8, new SecondaryButton("1. " + get, "arrow.up.right", action: () => Dighouse.App.OpenPage(link)).Tip($"Opens {service}'s page in your browser."),
                box.Named($"Paste the {field} for {title}"), checking ? new DigIndicator() : save,
                new SecondaryButton("Cancel", action: () => { (adding, value, said) = (false, "", null); Later(); }) { IsEnabled = !checking }).Left());
        }
        if (said is { } s)
            parts.Add(Ui.H(6, Glyph.Make(s.bad ? "exclamationmark.triangle" : "checkmark.circle.fill", 12.5 * Theme.Scale, color: s.bad ? Theme.Amber : Theme.Green),
                Ui.Text(s.text, 12.5, color: s.bad ? Theme.Amber : Theme.Green, wrap: true).Fill()));
        return Ui.V(8, parts.ToArray()).Margin(14, 10);
    }

    /// Ask the service whether it takes the key. A refusal keeps the box open; no answer saves it and says so.
    async Task Save()
    {
        var key = value.Trim();
        if (key.Length == 0 || checking) return;
        checking = true;
        Later();
        var taken = await Keys.Accepted(name, key);
        checking = false;
        if (taken == false) { said = ($"{service} did not accept this {field}. Copy it again and paste it whole.", true); Later(); return; }
        Keys.Write(name, key);
        (value, adding) = ("", false);
        said = taken == true ? ($"{service} accepted the {field}.", false) : ($"Saved. {service} could not be reached to check it, so the next search will show whether it works.", false);
        Later();
    }
}

/// Every tool the agent has, folded into the six stages of a search. A stage unfolds to its tools, each with one line.
public sealed class ToolsSettings : View
{
    static AppState App => Dighouse.App.State;
    string query = "";
    readonly HashSet<string> open = [];
    TextBox? search;
    Grid? listHost;

    bool Matches(ToolGuide.Tool tool) => query.Length == 0 || new[] { tool.Title, tool.Does, tool.Name }.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase));

    protected override UIElement Build()
    {
        var setup = App.Setup;
        Watch(setup, nameof(Setup.ToolsReady), nameof(Setup.ToolsBusy), nameof(Setup.ToolsProblem));
        var count = ToolGuide.ToolCount;
        search ??= Pieces.Field($"Search {count} tools", 13);
        search.Text = query;
        search.TextChanged += (_, _) => { query = search.Text.Trim(); Fill(); };
        listHost = new Grid();
        Fill();
        return Ui.V(14,
            SettingsPage.GroupTitle("What the agent can do", SettingsPage.StatusWord(setup.ToolsReady ? true : setup.ToolsBusy ? null : false,
                setup.ToolsReady ? $"{count} tools ready" : setup.ToolsBusy ? "Preparing" : setup.ToolsProblem ?? "Not prepared")),
            Example(),
            Ui.Text("Each line below is a tool: one job the agent does by itself when your request needs it. You never run one. They are grouped by the six stages of a search.", 13, color: Theme.Dim, wrap: true),
            Ui.H(6, Glyph.Make("magnifyingglass", 12 * Theme.Scale, color: Theme.Faint), search.Fill()),
            listHost,
            SettingsPage.GroupTitle("Other apps the agent can use", Ui.Text("Connected in Codex on this PC", 12.5, color: Theme.Faint)),
            new MoreTools());
    }

    /// The stages and their tools, drawn again in place as the search words change, so the box keeps its letters.
    void Fill()
    {
        if (listHost is null) return;
        var shown = ToolGuide.Packs.Select((pack, i) => (number: i + 1, pack, tools: pack.Tools.Where(Matches).ToList())).Where(g => g.tools.Count > 0).ToList();
        listHost.Children.Clear();
        if (shown.Count == 0) { listHost.Children.Add(Ui.Text("No tool matches.", 13, color: Theme.Faint)); return; }
        var rows = new List<UIElement?>();
        foreach (var (group, index) in shown.Select((g, i) => (g, i)))
        {
            if (index > 0) rows.Add(Pieces.Hairline());
            // A search unfolds every stage that holds a match.
            var unfolded = query.Length > 0 || open.Contains(group.pack.Id);
            var head = Ui.H(12, Pieces.IconTile(group.pack.Icon, 30),
                Ui.V(2, Ui.Text($"{group.number}. {group.pack.Title}", 13.5, Ui.Semibold), Ui.Text(group.pack.Summary, 12.5, color: Theme.Dim, wrap: true)).Fill(),
                Ui.Text($"{group.tools.Count} tool{(group.tools.Count == 1 ? "" : "s")}", 12.5, color: Theme.Faint),
                Glyph.Make(unfolded ? "chevron.down" : "chevron.right", 10 * Theme.Scale, medium: true, Theme.Faint)).Margin(14);
            var id = group.pack.Id;
            rows.Add(new RowButton(head, unfolded, () => { if (!open.Remove(id)) open.Add(id); Fill(); }) { IsEnabled = query.Length == 0, Padding = new Thickness(0) }
                .Named($"{group.pack.Title}, {group.tools.Count} tools"));
            if (unfolded)
                rows.Add(Ui.V(8, group.tools.Select(tool => (UIElement)Ui.H(12, VerticalAlignment.Top, Ui.Text(tool.Title, 13, Ui.Medium, wrap: true).Size(width: 190 * Theme.Scale),
                    Ui.Text(tool.Does, 12.5, color: Theme.Dim, wrap: true).Fill()).Tip($"The agent calls this tool {tool.Name}")).ToArray()).Margin(56, 0, 14, 14));   // aligns under the stage's name
        }
        listHost.Children.Add(Pieces.Panel(Ui.V(0, rows.ToArray())));
    }

    /// One request, followed through: what was asked, the tools the agent used for it, and what came back.
    static UIElement Example()
    {
        static UIElement Step(string title, string icon, UIElement content) =>
            Ui.V(6, Ui.H(6, Glyph.Make(icon, 11.5 * Theme.Scale, medium: true, Theme.Faint), Ui.Text(title, 12, Ui.Semibold, Theme.Faint)).Left(), content).Margin(14);
        static UIElement Arrow() => Glyph.Make("arrow.right", 11 * Theme.Scale, medium: true, Theme.Faint).Middle();
        static UIElement Used(string glyph, string text) => Ui.H(6, Glyph.Make(glyph, 13 * Theme.Scale, color: Theme.Tan), Ui.Text(text, 13, color: Theme.Tan)).Left();
        var row = new Grid();
        UIElement[] cells =
        [
            Step("You ask", "person", Ui.Text("“Is there open lidar over the Newark Earthworks?”", 13, wrap: true)), Arrow(),
            Step("The agent uses two tools", "wrench.and.screwdriver", Ui.V(4, Used("mappin.and.ellipse", "Find a place"), Used("dig.mound", "Find lidar for an area"))), Arrow(),
            Step("You get", "text.bubble", Ui.Text("An answer that names each survey over that ground.", 13, wrap: true)),
        ];
        foreach (var (cell, i) in cells.Select((c, i) => (c, i)))
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = i % 2 == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn((FrameworkElement)cell, i);
            row.Children.Add(cell);
        }
        return Pieces.Panel(row);
    }
}

/// What happens when a person asks for something, as four sentences with how each part stands, and the models to use.
public sealed class RunSettings : View
{
    static AppState App => Dighouse.App.State;

    /// The makers behind the models, read from each model's name, with how many of theirs there are.
    static List<(string family, int count)> Makers(IReadOnlyList<ModelInfo> models)
    {
        (string key, string name)[] known = [("claude", "Claude"), ("gpt", "GPT"), ("grok", "Grok"), ("kimi", "Kimi"), ("glm", "GLM"), ("qwen", "Qwen"), ("deepseek", "DeepSeek"), ("llama", "Llama")];
        var counts = new Dictionary<string, int>();
        foreach (var m in models)
        {
            var text = (m.Id + " " + m.Name).ToLowerInvariant();
            var family = known.FirstOrDefault(k => text.Contains(k.key)).name ?? "Other";
            counts[family] = counts.GetValueOrDefault(family) + 1;
        }
        var list = known.Where(k => counts.ContainsKey(k.name)).Select(k => (k.name, counts[k.name])).OrderByDescending(p => p.Item2).ToList();
        if (counts.TryGetValue("Other", out var other)) list.Add(("Other", other));
        return list;
    }

    protected override UIElement Build()
    {
        var (engine, setup) = (App.Engine, App.Setup);
        Watch(App, nameof(AppState.Starting), nameof(AppState.ModelID), nameof(AppState.UserName));
        Watch(engine, nameof(Engine.Ready), nameof(Engine.Models), nameof(Engine.Problem));
        Watch(setup, nameof(Setup.ToolsReady), nameof(Setup.ToolsBusy), nameof(Setup.Codex), nameof(Setup.Uv));
        var routed = setup.OcxRunning || engine.Models.Any(m => m.Id.Contains('/'));
        var line = Pieces.Hairline().Margin(48, 0, 0, 0);   // aligns under the names
        var four = Pieces.Panel(Ui.V(0,
            Part(1, "You", "type what you want, in your own words.", true, App.UserName, null), line,
            Part(2, "The model", "reads it and chooses the next step.", engine.Ready && !App.Starting ? true : null, App.Starting ? "Starting" : engine.Ready ? App.ModelName : "Waiting",
                new SecondaryButton("Change", action: () => App.SettingsSection = SettingsSection.Account) { IsEnabled = engine.Ready }.Named("Change the model")),
            Pieces.Hairline().Margin(48, 0, 0, 0),
            // The short version here; About has the full one.
            Part(3, "The engine", "is Codex, a program on this PC. It carries the step out.", setup.Codex is null ? false : App.Starting ? null : engine.Ready,
                setup.Codex is null ? "Codex not found" : App.Starting ? "Starting" : engine.Ready ? "Codex " + AccountSettings.Version(setup.CodexVersion) : engine.Problem ?? "Not running",
                setup.Codex is null ? new PrimaryButton("Get Codex", action: () => Dighouse.App.OpenPage("https://github.com/openai/codex"))
                    : new SecondaryButton("Restart", action: () => _ = App.Boot()) { IsEnabled = !App.Starting }.Tip("Use this after signing in to Codex or changing its settings. Running work stops.").Named("Restart the engine")),
            Pieces.Hairline().Margin(48, 0, 0, 0),
            Part(4, "The tools", "do the work: fetch lidar, check a find, keep the record.", setup.ToolsReady ? true : setup.ToolsBusy ? null : false,
                setup.ToolsReady ? $"{ToolGuide.ToolCount} ready" : setup.ToolsBusy ? "Preparing" : setup.Uv is null ? "Needs uv" : setup.ToolsProblem ?? "Not prepared",
                setup.ToolsReady || setup.ToolsBusy ? new SecondaryButton("See them", action: () => App.SettingsSection = SettingsSection.Tools)
                    : setup.Uv is null ? new PrimaryButton("Get uv", action: () => Dighouse.App.OpenPage("https://docs.astral.sh/uv/getting-started/installation/"))
                    : new PrimaryButton("Prepare", action: async () => { await setup.PrepareTools(); await App.Boot(); })),
            Pieces.Hairline(),
            Ui.H(8, Glyph.Make("arrow.uturn.backward", 10 * Theme.Scale, medium: true, Theme.Faint), Ui.Text("The model reads each result and chooses again, until the work is done.", 12.5, color: Theme.Faint, wrap: true).Fill()).Margin(14, 8)));
        var own = engine.Models.Count(m => AppState.OnThisAccount(m.Id));
        var models = new List<UIElement?>
        {
            SettingsPage.Row(routed ? $"{own} with your ChatGPT sign-in, {engine.Models.Count - own} more through OpenCodex" : $"{engine.Models.Count} with your sign-in",
                routed ? "OpenCodex is a router on this PC that adds other makers' models. The start of a model's name is the account it runs on."
                    : "OpenCodex, a router you can add, brings other makers' models. Dighouse does not need it.",
                new SecondaryButton("OpenCodex", "arrow.up.right", action: () => Dighouse.App.OpenPage("https://github.com/lidge-jun/opencodex"))),
        };
        if (engine.Ready)
            models.Add(new Flow([.. Makers(engine.Models).Select(m => (UIElement)Ui.Box(Ui.H(6, Ui.Text(m.family, 12, Ui.Medium), Ui.Text($"{m.count}", 12, color: Theme.Faint)),
                Theme.Ink(0.06), 12, new Thickness(10, 0, 10, 0)).Size(height: 24))]).Margin(14, 0, 14, 12));
        models.Add(Pieces.Hairline());
        models.Add(SettingsPage.Row("The web", "The agent can search the web and read pages and PDFs that need no sign-in.", SettingsPage.StatusWord(true, "On")));
        return Ui.V(14,
            SettingsPage.GroupTitle("When you ask for something", SettingsPage.StatusWord(engine.Ready && setup.ToolsReady ? true : App.Starting ? null : false,
                engine.Ready && setup.ToolsReady ? "All four are ready" : App.Starting ? "Starting" : "Something is not ready")),
            four,
            SettingsPage.GroupTitle("Models you can use", engine.Ready ? SettingsPage.StatusWord(true, $"{engine.Models.Count} in all") : null),
            Pieces.Panel(Ui.V(0, models.ToArray())));
    }

    /// One part on one line: its number in the order a request passes through, what it is and does, how it stands, and
    /// the one thing you can do about it.
    static UIElement Part(int number, string title, string role, bool? ok, string status, UIElement? action)
    {
        var words = Ui.Text("", 13.5, wrap: true);
        words.Inlines.Add(new Run { Text = title, FontWeight = Ui.Semibold });
        words.Inlines.Add(new Run { Text = " " + role, Foreground = Theme.Dim });
        return Ui.H(12, Ui.Box(Ui.Text($"{number}", 11.5, Ui.Bold, Theme.Tan).Centre().Middle(), Theme.Brush("tan", 0.14), 11).Size(22, 22), words.Fill(), SettingsPage.StatusWord(ok, status), action)
            .Margin(14, 8).MinHeight(46);
    }
}
