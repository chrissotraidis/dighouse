using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace Dighouse;

/// The tutorial's bar under the top bar: which step this is, one sentence, and a way out.
public sealed class CoachBar : View
{
    static AppState App => Dighouse.App.State;

    protected override UIElement Build()
    {
        // The step depends on the run and on the project's files, so the bar follows those too. The tutorial moves on
        // when the project or the page changes in the way its step asked for.
        void Moved() { App.AdvanceTutorial(); Later(); }
        Watch(App, "tutorial", Moved, nameof(AppState.TutorialOn), nameof(AppState.TutorialProject), nameof(AppState.TutorialReached), nameof(AppState.Route), nameof(AppState.Tab),
              nameof(AppState.Reviewing), nameof(AppState.DraftProject));
        Watch(App.Store, "tutorial", Moved, nameof(ProjectStore.Current), nameof(ProjectStore.Tiles), nameof(ProjectStore.Candidates));
        Watch(App.Chat, "tutorial", Moved, nameof(ChatModel.Running));
        if (App.TutorialStep is not { } step) return new Border();
        FrameworkElement mark = step.Working ? new DigIndicator(16) : Glyph.Make("dig.trowel", 16 * Theme.Scale, color: Theme.Tan);
        var words = Ui.V(2, Ui.Text(step.Done ? "First project: done" : $"First project · Step {step.Number} of {Tutorial.Count} · {step.Title}", 12, Ui.Semibold, Theme.Tan),
            Ui.Text(step.Words, 13.5, wrap: true)).Fill();
        Pressable button = step.Done
            ? new PrimaryButton("Finish", action: () => { App.TutorialOn = false; App.GoHome(); })
            : new SecondaryButton("Leave", action: () => App.TutorialOn = false).Tip("Leave the tutorial. Home brings it back at this step.");
        var bar = Ui.H(12, Ui.Z(mark).Size(width: 30), words, button).Margin(16, 10);
        return Ui.Z(new Border { Background = Theme.Brush("tan", 0.1), Child = bar }, Pieces.Hairline().Bottom()).Named("First project tutorial");
    }
}

/// The ring around the control the tutorial is pointing at. It breathes, unless Windows is set to show no animations.
public static class Coach
{
    sealed class Ringed : Grid
    {
        readonly Tutorial.Target target;
        readonly Border ring;
        Storyboard? breathing;

        public Ringed(FrameworkElement content, Tutorial.Target target, double radius)
        {
            this.target = target;
            ring = new Border
            {
                BorderBrush = Theme.Accent, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(radius + 4), Margin = new Thickness(-4), IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            };
            Children.Add(content);
            Children.Add(ring);
            Loaded += (_, _) =>
            {
                App.State.PropertyChanged += Changed;
                App.State.Store.PropertyChanged += Changed;
                App.State.Chat.PropertyChanged += Changed;
                Show();
            };
            Unloaded += (_, _) =>
            {
                App.State.PropertyChanged -= Changed;
                App.State.Store.PropertyChanged -= Changed;
                App.State.Chat.PropertyChanged -= Changed;
                breathing?.Stop();
            };
        }

        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Show();

        void Show()
        {
            var on = App.State.TutorialTarget == target;
            if (on == (ring.Visibility == Visibility.Visible)) return;
            ring.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            // Narrator says so too, since it cannot see the ring.
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(Children[0], on ? "The tutorial's next step" : "");
            breathing?.Stop();
            if (!on || Motion.Reduce) return;
            var pulse = new DoubleAnimation { From = 1, To = 0.45, Duration = TimeSpan.FromSeconds(0.9), AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
            Storyboard.SetTarget(pulse, ring);
            Storyboard.SetTargetProperty(pulse, "Opacity");
            breathing = new Storyboard { Children = { pulse } };
            breathing.Begin();
        }
    }

    /// Marks a control the tutorial can point at.
    public static FrameworkElement Ring(FrameworkElement content, Tutorial.Target target, double radius = 10) => new Ringed(content, target, radius);
}
