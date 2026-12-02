using System.Text.Json.Nodes;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Dighouse;

/// A page of the app's own, drawn by WebView2: a map or a 3D view, from the files in Web/ beside the app. It loads
/// only its own files and whatever its page asks for (map tiles); it never goes to another page; and what it tells
/// the app comes as a web message that is read as data and nothing more. The Mac draws the same with MapKit and
/// SceneKit, which Windows does not have.
public sealed class WebPage : Grid
{
    /// The address the app's own files are served at, inside WebView2 only.
    const string Host = "app.dighouse";
    /// Credits on a map link to these, and open in the person's own browser.
    static readonly string[] Credits = ["openfreemap.org", "openstreetmap.org", "www.openstreetmap.org", "openmaptiles.org", "www.openmaptiles.org", "maplibre.org"];

    readonly WebView2 web = new();
    readonly List<string> waiting = [];
    bool ready, starting;

    /// What the page said, as a JSON object. Anything else it sends is dropped.
    public event Action<JsonObject>? Heard;

    public WebPage(string page)
    {
        web.DefaultBackgroundColor = Theme.Named("side");
        Children.Add(web);
        Loaded += async (_, _) =>
        {
            if (starting) return;
            starting = true;
            try { await web.EnsureCoreWebView2Async(); }
            catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { Log($"WebView2 did not start: {e.Message}"); return; }
            var core = web.CoreWebView2;
            var settings = core.Settings;
            settings.AreHostObjectsAllowed = false;
            settings.AreDefaultContextMenusEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.IsZoomControlEnabled = false;
            settings.IsGeneralAutofillEnabled = false;
            settings.IsPasswordAutosaveEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = false;
#if !DEBUG
            settings.AreDevToolsEnabled = false;
#endif
            core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "Web"), CoreWebView2HostResourceAccessKind.DenyCors);
            // For working on a page: DIGHOUSE_WEB_LOG names a file that gets what the page writes to its console.
            if (log is not null)
            {
                foreach (var domain in new[] { "Runtime", "Log" }) await core.CallDevToolsProtocolMethodAsync(domain + ".enable", "{}");
                foreach (var name in new[] { "Runtime.consoleAPICalled", "Runtime.exceptionThrown", "Log.entryAdded" })
                    core.GetDevToolsProtocolEventReceiver(name).DevToolsProtocolEventReceived += (_, e) => Log(name + " " + e.ParameterObjectAsJson);
            }
            core.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith($"https://{Host}/{page}")) e.Cancel = true; };
            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var link) && link.Scheme == "https" && Credits.Contains(link.Host)) App.OpenPage(link.ToString());
            };
            core.WebMessageReceived += (_, e) =>
            {
                if (!e.Source.StartsWith($"https://{Host}/")) return;
                string? text;
                try { text = e.TryGetWebMessageAsString(); } catch (ArgumentException) { return; }
                if (Json.ParseObject(text) is { } message) Heard?.Invoke(message);
            };
            core.NavigationCompleted += (_, e) =>
            {
                Log($"loaded {page}: {(e.IsSuccess ? "yes" : e.WebErrorStatus.ToString())}");
                ready = true;
                foreach (var json in waiting) core.PostWebMessageAsJson(json);
                waiting.Clear();
            };
            web.Source = new Uri($"https://{Host}/{page}");
        };
    }

    /// Tell the page something, as JSON. Before the page has loaded, it waits.
    public void Send(JsonNode data)
    {
        var json = data.ToJsonString();
        if (ready && web.CoreWebView2 is { } core) core.PostWebMessageAsJson(json); else waiting.Add(json);
    }

    static readonly string? log = Environment.GetEnvironmentVariable("DIGHOUSE_WEB_LOG") is { Length: > 0 } file ? file : null;

    static void Log(string line)
    {
        if (log is null) return;
        try { File.AppendAllText(log, $"{DateTime.Now:HH:mm:ss} {line}\n"); } catch (IOException) { }
    }
}
