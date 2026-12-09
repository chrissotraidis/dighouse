using System.Diagnostics;
using System.Text;

namespace Dighouse;

public static class Shell
{
    /// Run a program and collect what it prints. No console window opens.
    public static async Task<(int code, string output)> Run(string exe, IEnumerable<string> args, IDictionary<string, string>? env = null,
                                                              string? folder = null, string? input = null)
    {
        return await Run(Quiet(exe, args, env, folder), input).ConfigureAwait(false);
    }

    public static async Task<(int code, string output)> Run(ProcessStartInfo start, string? input = null)
    {
        start.RedirectStandardInput = input is not null;
        try
        {
            using var p = Process.Start(start) ?? throw new InvalidOperationException("The program did not start.");
            var text = new StringBuilder();
            var gate = new object();
            void Take(object _, DataReceivedEventArgs e) { if (e.Data is not null) lock (gate) text.AppendLine(e.Data); }
            p.OutputDataReceived += Take;
            p.ErrorDataReceived += Take;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            if (input is not null)
            {
                await p.StandardInput.WriteAsync(input).ConfigureAwait(false);
                p.StandardInput.Close();
            }
            await p.WaitForExitAsync().ConfigureAwait(false);
            p.WaitForExit();   // lets the last lines arrive
            lock (gate) return (p.ExitCode, text.ToString());
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return (-1, e.Message);
        }
    }

    /// How every child process is started: with no window, its output read as UTF-8, and its own environment when given.
    public static ProcessStartInfo Quiet(string exe, IEnumerable<string> args, IDictionary<string, string>? env = null, string? folder = null)
    {
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) start.ArgumentList.Add(a);
        // In Dighouse's own folder unless told otherwise, never in the app's: a program left running in the app's folder
        // keeps the installer of a new version from replacing it (QA.md, the update check in READY_LOOP).
        start.WorkingDirectory = folder ?? Paths.Support;
        if (env is not null)
        {
            start.Environment.Clear();
            foreach (var (k, v) in env) start.Environment[k] = v;
        }
        return start;
    }

    /// This process's environment without what a Codex session adds to it. Started from inside the Codex app, an engine
    /// that inherits CODEX_WINDOWS_REGISTERED_CORE fails every sandboxed command (WINDOWS_LOOP.md, Log, W0).
    public static Dictionary<string, string> CleanEnvironment()
    {
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
        {
            var key = (string)e.Key;
            if (new[] { "OPENAI_BASE_URL", "ANTHROPIC_BASE_URL", "CLAUDECODE", "CLAUDE_CODE_ENTRYPOINT", "BROWSER" }.Contains(key, StringComparer.OrdinalIgnoreCase)) continue;
            if (key.StartsWith("CODEX_", StringComparison.OrdinalIgnoreCase)) continue;
            env[key] = (string?)e.Value ?? "";
        }
        return env;
    }

    /// The first of these files that exists.
    public static string? Existing(IEnumerable<string?> candidates) => candidates.FirstOrDefault(c => !string.IsNullOrEmpty(c) && File.Exists(c));

    /// A program on the PATH, by its name without an ending: "uv" finds uv.exe, "claude" finds claude.cmd.
    public static string? OnPath(string name, string? path = null)
    {
        var endings = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var dir in (path ?? Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var ending in OperatingSystem.IsWindows() ? endings : [""])
            {
                try
                {
                    var file = Path.Combine(dir.Trim('"'), name + ending.ToLowerInvariant());
                    if (File.Exists(file)) return file;
                }
                catch (ArgumentException) { }
            }
        }
        return null;
    }
}
