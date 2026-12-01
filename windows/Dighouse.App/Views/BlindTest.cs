using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Dighouse;

/// The list of known sites for a blind test, one press each.
public sealed class TestPicker : View
{
    static AppState App => Dighouse.App.State;
    Dictionary<string, string> scores = [];
    bool read;

    sealed class SiteCard : Pressable
    {
        public SiteCard(UIElement content, Action action)
        {
            Content = content;
            CornerRadius = new CornerRadius(12);
            BorderThickness = new Thickness(1);
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            VerticalContentAlignment = VerticalAlignment.Stretch;
            On(action);
        }

        protected override void Show()
        {
            Background = Theme.Ink(Hovering ? 0.06 : 0.035);
            BorderBrush = Hovering ? Theme.Brush("tan", 0.45) : Theme.Line;
        }
    }

    protected override UIElement Build()
    {
        if (!read)
        {
            read = true;
            scores = TestSites.LastScores(App.Store.Projects.Select(p => p.Path));
        }
        var bounds = Dighouse.App.Window.Bounds;
        var groups = new List<UIElement?>();
        foreach (var (underwater, title) in new[] { (false, "On land"), (true, "Under water") })
        {
            groups.Add(Ui.Text(title, 12.5, Ui.Semibold, Theme.Dim));
            groups.Add(new CardGrid(TestSites.All.Where(s => s.Underwater == underwater).Select(s => (UIElement)Card(s)).ToArray()) { Least = 330, Gap = 10 }.Margin(0, 0, 0, 6));
        }
        var list = Ui.Scroll(Ui.V(10, groups.ToArray()));
        list.MaxHeight = Math.Max(320, bounds.Height - 260);
        return Ui.V(14, Ui.H(8, Glyph.Make("dig.grid", 16 * Theme.Scale, color: Theme.Tan), Ui.Text("Test it on a known site", 17, Ui.Semibold), Ui.Spacer(),
                new SecondaryButton("Cancel", action: () => App.TestPicking = false)),
            Ui.Text("The agent is not told which site it is. It looks at the ground, marks what it finds, then is scored against what is published. A test takes about five minutes.", 13, color: Theme.Dim, wrap: true),
            list).Margin(24).Size(width: Math.Min(860, Math.Max(520, bounds.Width - 40)));
    }

    FrameworkElement Card(TestSites.Site site)
    {
        FrameworkElement picture = StartPictures.Of(site.Image) is { } source ? Images.Filling(source) : new Border { Background = Theme.Ink(0.04) };
        (picture.Width, picture.MinHeight) = (112, 96);
        var words = Ui.V(2, Ui.H(6, Ui.Text(site.Title, 13.5, Ui.Semibold, lines: 1), Ui.Text(site.Place, 11.5, color: Theme.Faint, lines: 1)).Left(), Ui.Text(site.About, 12, color: Theme.Dim, lines: 2),
            site.Tests.Length > 0 ? Ui.Text("Tests: " + site.Tests, 11.5, Ui.Medium, Theme.Tan, lines: 1).Margin(0, 2, 0, 0) : null,
            scores.GetValueOrDefault(site.Id) is { } score ? Ui.Text(score, 11.5, color: Theme.Faint) : null).Margin(10).Fill();
        var card = new SiteCard(new Border { CornerRadius = new CornerRadius(11), Child = Ui.H(0, VerticalAlignment.Stretch, picture, words) }, () => App.StartTest(site));
        return card.Tip($"Start a blind test on {site.Title}").Named(site.Title);
    }
}
