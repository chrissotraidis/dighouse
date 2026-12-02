using System.Text;

namespace Dighouse;

public static class Paths
{
    /// The home folder. DIGHOUSE_HOME points a copy of the app at another, empty home, so a first run can be tried
    /// without touching the real one.
    public static string Home => Environment.GetEnvironmentVariable("DIGHOUSE_HOME") is { Length: > 0 } other
        ? other : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    static string Made(string dir) { try { Directory.CreateDirectory(dir); } catch (IOException) { } return dir; }

    /// Dighouse's own folder: %LOCALAPPDATA%\Dighouse, where the Mac has ~/Library/Application Support/Dighouse.
    public static string Support => Made(Path.Combine(
        Environment.GetEnvironmentVariable("DIGHOUSE_HOME") is { Length: > 0 }
            ? Path.Combine(Home, "AppData", "Local")
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Dighouse"));

    /// Where chats that belong to no project run.
    public static string General => Made(Path.Combine(Support, "General"));

    /// Downloaded lidar, where the Mac has ~/.cache/dighouse. The tools are told of it (DIGHOUSE_CACHE).
    public static string Cache => Path.Combine(Support, "cache");

    /// Free keys for open data services, where the tools look for them (DIGHOUSE_KEYS).
    public static string Keys => Path.Combine(Support, "keys.json");

    /// The engine's own folder. Codex saves every chat in its home folder, and the Codex app lists that folder, so with
    /// the shared ~/.codex Dighouse's chats filled the Codex sidebar. Here they stay in Dighouse.
    public static string CodexHome => Made(Path.Combine(Support, "Codex"));

    /// The person's own Codex folder.
    public static string Codex => Path.Combine(Home, ".codex");

    /// Set up the engine's folder before it starts. The sign-in is shared with Codex, so signing in once (codex login) is
    /// enough. From ~/.codex/config.toml it takes only how models are reached (the base URL, the model list, providers and
    /// profiles) and the plugins the person installed, not Codex's own projects, hooks or tool servers. Run at every
    /// launch, so a change to the router carries over.
    ///
    /// The Mac shares the sign-in and the plugins through symbolic links, which Windows allows only in Developer Mode or
    /// to an administrator. Here the plugins folder is a junction, which needs neither, and the sign-in is a copy: the
    /// engine saves a sign-in by putting a new file in place of the old one, which a hard link would not follow. At each
    /// launch the newer of the two copies wins, so a sign-in refreshed on either side reaches the other.
    public static void PrepareCodexHome()
    {
        var home = CodexHome;
        ShareSignIn(Path.Combine(Codex, "auth.json"), Path.Combine(home, "auth.json"));
        var plugins = Path.Combine(Codex, "plugins");
        var link = Path.Combine(home, "plugins");
        if (Directory.Exists(plugins) && !Directory.Exists(link) && !File.Exists(link)) Junction(link, plugins);

        string text;
        try { text = File.ReadAllText(Path.Combine(Codex, "config.toml"), Encoding.UTF8); } catch (IOException) { return; }
        var written = EngineConfig(text, Codex);
        var target = Path.Combine(home, "config.toml");
        try
        {
            if (!File.Exists(target) || File.ReadAllText(target, Encoding.UTF8) != written) File.WriteAllText(target, written, new UTF8Encoding(false));
        }
        catch (IOException) { }
    }

    /// What Dighouse's engine takes from the person's config.toml.
    public static string EngineConfig(string text, string codex)
    {
        string[] keep = ["model_providers", "profiles", "shell_environment_policy", "features", "plugins", "marketplaces"];
        var output = new List<string> { "# Written by Dighouse at each launch from ~/.codex/config.toml: how models are reached, and installed plugins.", "" };
        string? table = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var t = line.Trim(' ', '\t');
            if (t.StartsWith('[') && t.EndsWith(']')) table = t.Trim('[', ']', ' ').Replace("\"", "");
            if (table is not null)
            {
                if (keep.Any(k => table == k || table.StartsWith(k + "."))) output.Add(line);
            }
            else if (!(t.StartsWith("notify") || t.StartsWith("model ") || t.StartsWith("model=")))
            {
                // The top of the file: the base URL and the model list; Dighouse chooses the model itself.
                output.Add(Anchored(line, codex));
            }
        }
        return string.Join("\n", output) + "\n";
    }

    /// A file named relative to ~/.codex (OpenCodex writes model_catalog_json = "opencodex-catalog.json") would be
    /// looked for in Dighouse's own Codex folder, where it is missing, and the engine stops. Such a path is written in full.
    public static string Anchored(string line, string codex)
    {
        var split = line.IndexOf('=');
        if (split < 0) return line;
        var key = line[..split].Trim();
        var value = line[(split + 1)..].Trim();
        if (!(key.EndsWith("_json") || key.EndsWith("_file")) || value.Length <= 2 || !value.StartsWith('"') || !value.EndsWith('"')) return line;
        var path = value[1..^1];
        if (path.StartsWith('/') || path.StartsWith('~') || Path.IsPathRooted(path)) return line;
        return $"{key} = {Toml(Path.Combine(codex, path))}";
    }

    /// Text as a TOML string. Windows paths are full of backslashes, which TOML reads as escapes unless doubled.
    public static string Toml(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    /// Keep the two copies of the sign-in the same: the one refreshed last wins. Nothing is made where the person has not signed in.
    public static void ShareSignIn(string theirs, string ours)
    {
        try
        {
            var (a, b) = (File.Exists(theirs), File.Exists(ours));
            if (a && (!b || Refreshed(theirs) >= Refreshed(ours))) CopyIfChanged(theirs, ours);
            else if (a && b) CopyIfChanged(ours, theirs);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// When a sign-in file was last refreshed, from the file itself, else from when it was written.
    static DateTimeOffset Refreshed(string file)
    {
        var said = Json.ParseObject(File.ReadAllText(file, Encoding.UTF8)).Str("last_refresh");
        return DateTimeOffset.TryParse(said, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var when)
            ? when : File.GetLastWriteTimeUtc(file);
    }

    static void CopyIfChanged(string from, string to)
    {
        var bytes = File.ReadAllBytes(from);
        if (File.Exists(to) && File.ReadAllBytes(to).AsSpan().SequenceEqual(bytes)) return;
        var tmp = to + ".dighouse-tmp";
        File.WriteAllBytes(tmp, bytes);
        File.Move(tmp, to, overwrite: true);
    }

    /// A folder that stands for another, which Windows lets anyone make. Elsewhere, a symbolic link.
    static void Junction(string link, string target)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // Waited for here and now, on whichever thread asked: this runs as the engine starts, on the window's own thread.
                using var made = System.Diagnostics.Process.Start(Shell.Quiet("cmd.exe", ["/c", "mklink", "/J", link, target]));
                made?.WaitForExit(5000);
            }
            else Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    /// Folders that Windows keeps in OneDrive. Files there go offline, and every read of one waits for a download, so
    /// Dighouse offers to move projects out of them. Documents and Desktop are inside the OneDrive folder when they sync.
    public static List<string> CloudFolders
    {
        get
        {
            var found = new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }
                .Select(Environment.GetEnvironmentVariable).Where(v => !string.IsNullOrEmpty(v)).Select(v => v!.TrimEnd('\\', '/'))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (Settings.Shared.String("cloudFolderForTest") is { Length: > 0 } test) found.Add(test);
            return found;
        }
    }

    public static bool InCloud(string path) => CloudFolders.Any(c => Same(path, c) || Inside(path, c));

    static bool Same(string a, string b) => string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    /// Whether a path is somewhere under a folder.
    public static bool Inside(string path, string folder)
    {
        var f = folder.TrimEnd('\\', '/');
        return path.Length > f.Length + 1 && path.StartsWith(f, StringComparison.OrdinalIgnoreCase) && path[f.Length] is '\\' or '/';
    }

    /// Where projects go when they leave OneDrive: the chosen projects folder if it is on this PC, else Dighouse in the home folder.
    public static string LocalProjectsHome => ProjectsHome;

    /// Where new projects go: Dighouse in the home folder, or the folder the person chose in Settings if it is not kept
    /// in OneDrive. Projects made earlier stay where they are; Home offers to move any that sit in OneDrive.
    public static string ProjectsHome =>
        Settings.Shared.String("projectsHome") is { Length: > 0 } custom && !InCloud(custom) ? custom : Path.Combine(Home, "Dighouse");

    /// The person's GitHub folder, used for a project only when they ask to work out of it.
    public static string GithubHome => Settings.Shared.String("githubHome") is { Length: > 0 } custom ? custom : Path.Combine(Home, "GitHub");

    /// Why the GitHub folder can't hold projects, or null when it can.
    public static string? GithubProblem
    {
        get
        {
            var path = GithubHome;
            if (InCloud(path)) return "Your GitHub folder is kept in OneDrive, where files go offline, so projects can't go there.";
            if (!Directory.Exists(path)) return "There is no GitHub folder in your home folder.";
            return null;
        }
    }

    /// The person's name as Windows shows it on the sign-in screen ("Chris Sotraidis"), else their account's short name.
    public static string FullName
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                var name = new System.Text.StringBuilder(256);
                var size = (uint)name.Capacity;
                if (GetUserNameEx(3, name, ref size) && name.Length > 0) return name.ToString();   // 3: the display name
            }
            return Environment.UserName;
        }
    }

    [System.Runtime.InteropServices.DllImport("secur32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern bool GetUserNameEx(int format, System.Text.StringBuilder name, ref uint size);

    /// A path as a person reads it, with the home folder as ~.
    public static string Short(string path) => Inside(path, Home) ? "~" + path[Home.TrimEnd('\\', '/').Length..] : path;
}
