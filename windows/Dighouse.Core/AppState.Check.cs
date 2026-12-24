using System.Text.Json.Nodes;

namespace Dighouse;

/// Checking a second-opinion model from Settings: one lidar picture sent to it in a throwaway chat, and its answer.
public sealed partial class AppState
{
    readonly Dictionary<string, string> checkJobs = [];

    /// The last check of each second-opinion model from Settings: whether it answered, and what it said.
    public Dictionary<string, (bool ok, string text)> ModelCheck { get; } = [];

    void ModelChecked(string model, bool ok, string text)
    {
        ModelCheck[model] = (ok, text);
        Changed(nameof(ModelCheck));
    }

    /// A reason in a few words: the first sentence of what a provider said.
    public static string ShortReason(string text)
    {
        var first = text.Split(". ")[0].Trim();
        return first.Length > 140 ? first[..140] + "…" : first.TrimEnd('.') + ".";
    }

    /// Ask a model what one lidar picture shows, in a throwaway chat, to see that it answers and can read images.
    public void CheckModel(string id)
    {
        var picture = Path.Combine(AppContext.BaseDirectory, "starts", "borre.jpg");
        if (ModelInfo.Direct(id))
        {
            ModelChecked(id, true, "Asking…");
            _ = CheckDirect();
            async Task CheckDirect()
            {
                var (ok, text) = await ClaudeCode.DescribeDirect(id, picture);
                ModelChecked(id, ok, text);
            }
            return;
        }
        if (!Engine.Ready || ModelInfo.Unsupported(id)) return;
        ModelChecked(id, true, "Asking…");
        _ = Start();

        async Task Start()
        {
            try
            {
                var checkParams = new JsonObject { ["cwd"] = Paths.General, ["ephemeral"] = true, ["approvalPolicy"] = "never", ["model"] = id };
                Engine.ApplySandbox(checkParams, readOnly: true);
                var started = await Engine.Request("thread/start", checkParams);
                if (started.Obj("thread").Str("id") is not { } thread) throw new EngineError("No chat was created.");
                checkJobs[thread] = id;
                await Engine.Request("turn/start", new JsonObject
                {
                    ["threadId"] = thread, ["model"] = id, ["input"] = new JsonArray(
                        new JsonObject { ["type"] = "text", ["text"] = "This is a lidar picture of bare ground. In one short sentence, what does it show? Use no tools." },
                        new JsonObject { ["type"] = "localImage", ["path"] = picture }),
                });
            }
            catch (EngineError error) { ModelChecked(id, false, error.Message); }
        }
    }
}
