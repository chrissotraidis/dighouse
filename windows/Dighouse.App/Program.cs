using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Dighouse;

/// Where the app starts. Velopack's installer runs the app once with its own arguments when it installs, updates or
/// removes it, and Run answers those and quits; any other start goes on to the window, as WinUI's own start would.
public static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Velopack.VelopackApp.Build().Run();
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(started =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });
    }
}
