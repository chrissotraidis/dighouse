using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Dighouse;

/// One line of an in-app menu: a choice, a divider between groups, or a heading.
/// Every menu in the app is a list of these, so they all look and behave alike.
public sealed class MenuEntry
{
    public string Title = "";
    public string? Icon;
    /// A second line under the title.
    public string? Detail;
    /// A short word on the right, such as "3 left".
    public string? Note;
    /// Draws the note in amber, for something that needs attention.
    public bool Warn;
    /// Marks the current choice.
    public bool Checked;
    /// Why the choice cannot be used now. It is shown under the title, and the row is greyed.
    public string? Blocked;
    public bool IsDivider, IsHeader;
    public Action Action = () => { };

    public MenuEntry() { }
    public MenuEntry(string title, string? icon = null, Action? action = null) => (Title, Icon, Action) = (title, icon, action ?? (() => { }));

    public static MenuEntry Divider => new() { IsDivider = true };
    public static MenuEntry Header(string title) => new() { Title = title, IsHeader = true };
}

public static class Menus
{
    /// One choice in a menu: icon on the left, a tick on the right for the current choice.
    public static FrameworkElement Row(MenuEntry entry, Action action)
    {
        var second = entry.Blocked ?? entry.Detail;
        UIElement? icon = null;
        if (entry.Icon is { } name)
        {
            icon = second is not null ? Pieces.IconTile(name, 30) : Glyph.Make(name, 12.5 * Theme.Scale, color: Theme.Tan).Size(width: 18);
        }
        // A long name takes a second line rather than being cut short.
        var words = Ui.V(2, Ui.Text(entry.Title, 13.5, second is null ? Ui.Regular : Ui.Medium, lines: 2),
                            second is null ? null : Ui.Text(second, 12.5, color: Theme.Dim, lines: 3)).Fill();
        var note = entry.Note is null ? null : Ui.Text(entry.Note, 12, color: entry.Warn ? Theme.Amber : Theme.Faint);
        var tick = entry.Checked ? Glyph.Make("checkmark", 11, medium: true, Theme.Accent) : null;
        var row = new RowButton(Ui.H(10, icon, words, note, tick), selected: entry.Checked, action)
        {
            Padding = new Thickness(10, second is null ? 4 : 6, 10, second is null ? 4 : 6), MinHeight = 30,
            IsEnabled = entry.Blocked is null,
        };
        if (entry.Blocked is not null) row.Opacity = 0.55;
        return row.Named(entry.Title);
    }

    /// The body of every in-app menu: rows with the same padding, icons on the left and dividers between groups.
    public static FrameworkElement Panel(IEnumerable<MenuEntry> entries, double width, Action close, double maxHeight = 420)
    {
        var rows = new StackPanel { Spacing = 1 };
        foreach (var entry in entries)
        {
            if (entry.IsDivider) rows.Children.Add(Pieces.Hairline().Margin(0, 4));
            else if (entry.IsHeader) rows.Children.Add(Ui.Text(entry.Title, 12, Ui.Medium, Theme.Faint).Margin(10, 4));
            else rows.Children.Add(Row(entry, () => { close(); entry.Action(); }));
        }
        return new ScrollViewer
        {
            Content = rows, Width = width, MaxHeight = maxHeight, Padding = new Thickness(6),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
    }

    /// The dark surface every menu and popover floats on.
    static readonly Style Surface = MakeSurface();

    static Style MakeSurface()
    {
        var style = new Style(typeof(FlyoutPresenter));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Pop));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Theme.Ink(0.12)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        style.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(12)));
        style.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 0.0));
        style.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, 720.0));
        style.Setters.Add(new Setter(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled));
        return style;
    }

    /// Open anything as a popover beside a control. Escape or a click outside closes it.
    public static Flyout Popover(FrameworkElement anchor, Func<Action, UIElement> content, FlyoutPlacementMode placement = FlyoutPlacementMode.Bottom)
    {
        var flyout = new Flyout { Placement = placement, FlyoutPresenterStyle = Surface };
        flyout.Content = content(flyout.Hide);
        flyout.ShowAt(anchor);
        return flyout;
    }

    /// Open a menu beside a control.
    public static Flyout Show(FrameworkElement anchor, IEnumerable<MenuEntry> entries, double width = 240, FlyoutPlacementMode placement = FlyoutPlacementMode.Bottom) =>
        Popover(anchor, close => Panel(entries, width, close), placement);
}

/// A menu drawn as a pill with its current choice and a chevron.
public sealed class PillMenu : Pressable
{
    readonly bool quiet;

    public PillMenu(string title, Func<IEnumerable<MenuEntry>> entries, bool quiet = false, double width = 240)
    {
        this.quiet = quiet;
        var color = quiet ? Theme.Dim : Theme.Text;
        Content = Ui.H(4, Ui.Text(title, 12.5, color: color), Glyph.Make("chevron.down", 8.5 * Theme.Scale, medium: true, color));
        Padding = new Thickness(quiet ? 8 : 12, 0, quiet ? 8 : 12, 0);
        Height = 28;
        CornerRadius = new CornerRadius(14);
        BorderThickness = new Thickness(quiet ? 0 : 1);
        BorderBrush = Theme.Ink(0.16);
        this.Named(title);
        On(() => Menus.Show(this, entries(), width));
    }

    protected override void Show() => Background = Theme.Ink(quiet ? (Hovering ? 0.08 : 0) : Hovering ? 0.09 : 0.05);
}
