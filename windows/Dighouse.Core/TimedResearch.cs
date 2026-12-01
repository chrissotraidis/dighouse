using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Dighouse;

/// The goal engine owns the research turns. This clock owns deadlines and recovery
/// from a provider throttle, including when another chat is visible.
public sealed class TimedResearch
{
    public sealed record Session(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("deadline")] DateTimeOffset Deadline,
        [property: JsonPropertyName("closeAt")] DateTimeOffset CloseAt)
    {
        [JsonPropertyName("closing")] public bool Closing { get; init; }
        [JsonPropertyName("retries")] public int Retries { get; init; }
        [JsonPropertyName("retryAt")] public DateTimeOffset? RetryAt { get; init; }
        /// Whether an early close has already been turned back once.
        [JsonPropertyName("reopened")] public bool? Reopened { get; init; }
    }

    public Func<string, JsonObject, Task<JsonObject>>? Request;
    public Func<string, string?> Turn = _ => null;
    public Action<string, string> Announce = (_, _) => { };
    /// The project folder a session runs in, so the tool server can be told when it ends.
    public Func<string, string?> Folder = _ => null;

    readonly Settings defaults;
    const string Key = "timedResearchSessions";
    Dictionary<string, Session> sessions;
    readonly Dictionary<string, int> checkFailures = [];
    readonly Dictionary<string, CancellationTokenSource> timers = [];

    void Put(string id, Session? session)
    {
        if (session is null) sessions.Remove(id); else sessions[id] = session;
        defaults.Encode(Key, sessions);
    }

    public TimedResearch(Settings? defaults = null)
    {
        this.defaults = defaults ?? Settings.Shared;
        sessions = this.defaults.Decode<Dictionary<string, Session>>(Key) ?? [];
    }

    public List<string> ThreadIDs => sessions.Keys.ToList();

    public string? Model(string id) => sessions.GetValueOrDefault(id)?.Model;

    static string Short(DateTimeOffset when) => when.ToLocalTime().ToString("t", CultureInfo.CurrentCulture);

    public string? Status(string id)
    {
        if (sessions.GetValueOrDefault(id) is not { } session) return null;
        var end = Short(session.Deadline);
        if (session.RetryAt is { } retry && retry < session.Deadline)
            return "Retry at " + retry.ToLocalTime().ToString("T", CultureInfo.CurrentCulture) + " on " + session.Model + ". Ends at " + end + ".";
        return (session.Closing ? "Closing the session" : "Timed research on " + session.Model) + " · Ends at " + end;
    }

    public void Start(string id, string model, DateTimeOffset deadline, DateTimeOffset? now = null)
    {
        Put(id, new Session(model, deadline, Closing(deadline, now ?? DateTimeOffset.Now)));
        Schedule(id);
    }

    /// When the agent is asked to close: a fifth of the session before its end, at most ten minutes.
    public static DateTimeOffset Closing(DateTimeOffset deadline, DateTimeOffset? now = null) =>
        deadline.AddSeconds(-Math.Min(600, Math.Max(1, (deadline - (now ?? DateTimeOffset.Now)).TotalSeconds / 5)));

    /// Tells the tool server when a session in this project closes (private/state/session_until.json), so a sweep it
    /// prepares in the background fetches nothing and spends no usage after that.
    public static void MarkClose(string project, DateTimeOffset at)
    {
        try
        {
            var dir = Path.Combine(project, "private", "state");
            Directory.CreateDirectory(dir);
            var tmp = Path.Combine(dir, ".session_until.json.tmp");
            File.WriteAllText(tmp, (at.ToUnixTimeMilliseconds() / 1000.0).ToString(CultureInfo.InvariantCulture), new UTF8Encoding(false));
            File.Move(tmp, Path.Combine(dir, "session_until.json"), overwrite: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Restore()
    {
        foreach (var id in sessions.Keys.ToList()) After(id, TimeSpan.Zero);
    }

    /// The longest goal objective the engine accepts. A longer one is refused, and the session never starts.
    public const int ObjectiveLimit = 4000;

    /// The usage left at which a running session is closed (EASE_LOOP E1): it saves its record first, as at its deadline.
    public const int UsageFloor = 10;

    /// The account is nearly used up: every running session is asked to close now, as the timer does near the deadline,
    /// and ends within ten minutes. Nothing prepared in the background is fetched after this.
    public void CloseForUsage(int left, DateTimeOffset? at = null)
    {
        var now = at ?? DateTimeOffset.Now;
        foreach (var (id, s) in sessions.ToList())
        {
            if (s.Closing || s.CloseAt <= now) continue;
            var ends = now.AddSeconds(600);
            Put(id, new Session(s.Model, s.Deadline < ends ? s.Deadline : ends, now) { Retries = s.Retries, Reopened = true });
            if (Folder(id) is { } path) MarkClose(path, now);
            Announce(id, $"Only {left}% of the account's usage is left, so Dighouse is closing the session now. It saves its record first.");
            Schedule(id);
        }
    }

    public void Remove(string id)
    {
        checkFailures.Remove(id);
        if (timers.Remove(id, out var timer)) timer.Cancel();
        if (sessions.ContainsKey(id))
        {
            if (Folder(id) is { } path) MarkClose(path, DateTimeOffset.Now);
            Put(id, null);
        }
    }

    public void GoalChanged(string id, string status)
    {
        if (status is "complete" or "blocked" && ReopenIfEarly(id)) return;
        if (status is "complete" or "paused" or "budgetLimited" or "usageLimited" or "usage_limited" or "budget_limited") Remove(id);
    }

    /// A session the agent closes, or calls blocked, long before its deadline is reopened once with the next thing to do:
    /// the person chose the time. An early "complete" left four hours unused in the first session, and a "blocked" on one
    /// unplaceable control left 40 minutes unused in the third. A block from a provider limit waits for its retry instead.
    bool ReopenIfEarly(string id)
    {
        if (sessions.GetValueOrDefault(id) is not { } s || s.Closing || s.Reopened == true || s.RetryAt is not null
            || (s.CloseAt - DateTimeOffset.Now).TotalSeconds <= 10 * 60 || Request is not { } request) return false;
        Put(id, s with { Reopened = true });
        var end = Short(s.Deadline);
        var prompt = $"Dighouse's timer: the session runs until {end}. Keep the assessment you saved and leave aside what you cannot resolve, "
            + "then use the time on the next most useful pass: search a new area of open lidar where little is on record, or test a lead you listed. "
            + "Checkpoint as before. Dighouse will ask you to close shortly before the deadline.";
        _ = Quietly(request("thread/goal/set", new JsonObject { ["threadId"] = id, ["objective"] = prompt, ["status"] = "active" }));
        Announce(id, $"The agent stopped the session early; Dighouse asked it to keep going until {end}.");
        return true;
    }

    static async Task Quietly(Task task)
    {
        try { await task; } catch (EngineError) { }
    }

    public void Failed(string id, JsonObject error, DateTimeOffset? at = null)
    {
        var now = at ?? DateTimeOffset.Now;
        if (sessions.GetValueOrDefault(id) is not { RetryAt: null } session) return;
        var message = (error.Str("message") ?? "").ToLowerInvariant();
        var details = (error.At("codexErrorInfo")?.ToJsonString() ?? "").ToLowerInvariant();
        if (details.Contains("usagelimitexceeded") || message.Contains("quota") || message.Contains("usage limit")
            || !(message.Contains("429") || message.Contains("too many requests") || message.Contains("rate limit"))) return;
        if (session.Retries >= 3)
        {
            Announce(id, "The provider still limits requests after three retries. The session is blocked.");
            return;
        }
        var delay = RetryDelay(error, session.Retries, now);
        session = session with { RetryAt = now.AddSeconds(delay), Retries = session.Retries + 1 };
        Put(id, session);
        Announce(id, $"The provider limited this request. Retry scheduled on {session.Model} in {(int)Math.Ceiling(delay)} seconds, within the session deadline.");
        Schedule(id);
    }

    public static double RetryDelay(JsonObject error, int attempt, DateTimeOffset now)
    {
        var backoff = 15 * Math.Pow(2.0, attempt);
        var value = error.At("retryAfterSeconds") ?? error.At("retryAfter")
            ?? error.Obj("headers")?.FirstOrDefault(h => h.Key.Equals("retry-after", StringComparison.OrdinalIgnoreCase)).Value;
        var text = value is null ? "" : value.Shown();
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && double.IsFinite(seconds)) return Math.Max(seconds, backoff);
        if (DateTimeOffset.TryParseExact(text, "ddd, dd MMM yyyy HH:mm:ss 'GMT'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when))
            return Math.Max((when - now).TotalSeconds, backoff);
        var message = (error.Str("message") ?? "").ToLowerInvariant();
        var match = Regex.Match(message, @"(?:retry.after|try again in|retry in)[: =]+([0-9]+(?:\.[0-9]+)?)\s*(?:seconds?|s\b)");
        if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var said)) return Math.Max(said, backoff);
        return backoff;
    }

    void Schedule(string id)
    {
        if (sessions.GetValueOrDefault(id) is not { } s)
        {
            if (timers.Remove(id, out var old)) old.Cancel();
            return;
        }
        var next = s.RetryAt ?? (s.Closing ? s.Deadline : s.CloseAt);
        if (s.Deadline < next) next = s.Deadline;
        After(id, next - DateTimeOffset.Now);
    }

    /// Run the check for a chat after a wait, in place of any wait already set for it.
    void After(string id, TimeSpan wait)
    {
        if (timers.Remove(id, out var old)) old.Cancel();
        var timer = timers[id] = new CancellationTokenSource();
        var home = SynchronizationContext.Current;
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(wait > TimeSpan.Zero ? wait : TimeSpan.Zero, timer.Token); } catch (TaskCanceledException) { return; }
            if (timer.IsCancellationRequested) return;
            if (home is null) await Tick(id); else home.Post(_ => { _ = Tick(id); }, null);
        });
    }

    public async Task Tick(string id, DateTimeOffset? at = null)
    {
        var now = at ?? DateTimeOffset.Now;
        if (sessions.GetValueOrDefault(id) is not { } s || Request is not { } request) return;
        try
        {
            var reply = await request("thread/goal/get", new JsonObject { ["threadId"] = id });
            if (!sessions.ContainsKey(id)) return;
            var status = reply.Obj("goal").Str("status");
            if (status is not ("active" or "blocked")) { Remove(id); return; }
            // Blocked by the agent itself (found after a relaunch, or missed while the app was busy): turn it back once.
            if (status == "blocked" && Turn(id) is null && ReopenIfEarly(id)) { Schedule(id); return; }
            if (now >= s.Deadline)
            {
                var currentTurn = Turn(id);
                await request("thread/goal/set", new JsonObject { ["threadId"] = id, ["status"] = "paused" });
                if (!string.IsNullOrEmpty(currentTurn)) await Quietly(request("turn/interrupt", new JsonObject { ["threadId"] = id, ["turnId"] = currentTurn }));
                Remove(id);
                Announce(id, "The session reached its deadline and stopped.");
                return;
            }
            var canClose = status == "active";
            if (s.RetryAt is { } retry && now >= retry)
            {
                if (status == "blocked" && Turn(id) is null)
                {
                    await request("thread/goal/set", new JsonObject { ["threadId"] = id, ["status"] = "active" });
                    canClose = true;
                }
                if (sessions.GetValueOrDefault(id) is { } kept) Put(id, kept with { RetryAt = null });
            }
            if (now >= s.CloseAt && !s.Closing && sessions.GetValueOrDefault(id)?.RetryAt is null)
            {
                const string prompt = "Dighouse's timer, not the person: the deadline is near, so close this timed research session now. Use the latest checkpoint. Save the ranked assessment, the decisive next test, benchmark and deferred work, interventions and human decisions. Mark the goal complete after saving. Do not start another acquisition.";
                if (Turn(id) is { Length: > 0 } turn)
                {
                    await request("turn/steer", new JsonObject
                    {
                        ["threadId"] = id, ["expectedTurnId"] = turn,
                        ["input"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = prompt }),
                    });
                }
                else if (canClose)
                {
                    // The engine takes an objective of at most 4,000 characters: past that, the close is sent on its own.
                    var joined = (reply.Obj("goal").Str("objective") ?? "") + "\n\n" + prompt;
                    await request("thread/goal/set", new JsonObject { ["threadId"] = id, ["objective"] = joined.Length <= ObjectiveLimit ? joined : prompt, ["status"] = "active" });
                }
                if (sessions.GetValueOrDefault(id) is { } kept) Put(id, kept with { Closing = true });
            }
        }
        catch (EngineError error)
        {
            var attempts = checkFailures.GetValueOrDefault(id) + 1;
            checkFailures[id] = attempts;
            if (attempts == 1) Announce(id, $"Timed session check failed: {error.Message}");
            // Allow a busy engine to finish its transition before trying again.
            if (!sessions.ContainsKey(id)) return;
            double backoff = Math.Min(60, 5 * attempts);
            var left = (s.Deadline - DateTimeOffset.Now).TotalSeconds;
            After(id, TimeSpan.FromSeconds(Math.Max(0, left > 0 ? Math.Min(backoff, left) : backoff)));
            return;
        }
        checkFailures.Remove(id);
        Schedule(id);
    }
}
