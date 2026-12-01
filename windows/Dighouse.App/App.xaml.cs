using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Dighouse;

public partial class App : Application
{
    Window? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new Window { Title = "Dighouse" };
        window.Content = new TextBlock { Text = "Dighouse", Margin = new Thickness(32) };
        window.Activate();
    }
}
