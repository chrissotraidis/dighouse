using Microsoft.UI.Xaml;

namespace Dighouse;

/// Home. The whole page comes with W3 of the Windows loop; this much says where the person is and offers the guide.
public sealed class HomeView : View
{
    static AppState App => Dighouse.App.State;

    protected override UIElement Build()
    {
        Watch(App, nameof(AppState.UserName));
        var hello = App.FirstName.Length > 0 ? $"Welcome, {App.FirstName}" : "Welcome";
        return Ui.Scroll(Ui.V(16,
            Ui.Text(hello, 28, Ui.Bold),
            Ui.Text("Dighouse searches open lidar for places people built, and checks each find. You decide what it is.", 15, color: Theme.Dim, wrap: true),
            Pieces.Panel(Pieces.EmptyLine("dig.trowel", "Find something, the places to start and the blind test come to this page in the next step of the Windows loop."), 14),
            new SecondaryButton("Welcome guide", action: () => App.ShowWelcome = true).Left()).Margin(32).MaxWidth(720).Left());
    }
}
