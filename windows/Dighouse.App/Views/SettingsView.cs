using Microsoft.UI.Xaml;

namespace Dighouse;

/// Settings. The Windows loop builds the whole of it in W5; How it looks is here from the start, because the three
/// looks and the five text sizes are part of the window itself.
public sealed class SettingsPage : View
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
                                         action: () => App.Look = look.Name());
            if (chosen) { card.BorderBrush = Theme.Accent; card.Loaded += (_, _) => card.BorderBrush = Theme.Accent; }
            return (UIElement)card.Named(look.Name() + (chosen ? ", chosen" : "")).Fill();
        }).ToArray();
        var sizes = TextSize.All.Select(size => (UIElement)(App.TextSize == size.id
            ? new PrimaryButton(size.name, action: () => { })
            : new SecondaryButton(size.name, action: () => App.TextSize = size.id))).ToArray();
        return Ui.Scroll(Ui.V(24,
            Ui.Text("How it looks", 22, Ui.Semibold),
            Pieces.PageSection("Look", "Three looks. Earth is the app icon's own colours.", Ui.H(10, VerticalAlignment.Stretch, looks)),
            Pieces.PageSection("Text size", "Ctrl and + or − step through the same five sizes.", Ui.H(8, sizes).Left())).Margin(32).MaxWidth(720));
    }

    static UIElement Dot(Look look, string colour)
    {
        var was = Theme.Look;
        var found = Theme.ColourIn(look, colour);
        return new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 18, Height = 18, Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(found), Stroke = Theme.Line, StrokeThickness = 1 };
    }
}
