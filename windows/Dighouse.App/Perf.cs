using System.Globalization;
using Microsoft.UI.Dispatching;

namespace Dighouse;

/// Measuring how quickly the app answers (Perf.swift on the Mac). Off unless Dighouse is launched with -measure YES. A
/// watcher thread notes every time the window's thread stops answering for more than 250 ms, with what the app was
/// doing then. Everything goes to perf.log in Dighouse's own folder.
public static class Perf
{
    public static bool On => Settings.Shared.Bool("measure");
    static string File => Path.Combine(Paths.Support, "perf.log");
    /// What the app is doing, named in the stall lines.
    public static volatile string Label = "idle";
    static readonly object writing = new();

    public static void Log(string line)
    {
        if (!On) return;
        lock (writing)
            try { System.IO.File.AppendAllText(File, $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {line}\n"); }
            catch (IOException) { }
    }

    public static void StartWatching(DispatcherQueue window)
    {
        if (!On) return;
        Log($"watching, build {Updates.Current}");
        new Thread(() =>
        {
            while (true)
            {
                var sent = DateTime.Now;
                using var answered = new ManualResetEventSlim();
                if (!window.TryEnqueue(() => answered.Set())) return;
                if (!answered.Wait(250))
                {
                    answered.Wait();
                    Log($"stall {(int)(DateTime.Now - sent).TotalMilliseconds} ms during {Label}");
                }
                Thread.Sleep(50);
            }
        }) { IsBackground = true, Name = "Perf" }.Start();
    }
}

