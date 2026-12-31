using System.Diagnostics;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

public delegate Modalities StartModalities(Action<TraceEventType, string> log);

/// <summary>The Modalities a Robot serves one Recovery with. No two define a Recovery action of the same name.</summary>
public sealed class Modalities
{
    // An application may take a moment to show what an action did, and until then the old screen looks settled.
    private static readonly TimeSpan BeforeTheFirstCapture = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan BetweenCaptures = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan LongestSettling = TimeSpan.FromSeconds(5);

    private readonly IReadOnlyList<IModality> loaded;
    private readonly IReadOnlyDictionary<string, IModality> byAction;

    public Modalities(params IModality[] loaded)
    {
        this.loaded = loaded;
        byAction = loaded.SelectMany(modality => modality.Actions, (modality, action) => (action.Name, Modality: modality))
            .ToDictionary(defined => defined.Name, defined => defined.Modality);
    }

    public IReadOnlyList<RecoveryActionDefinition> Actions => loaded.SelectMany(modality => modality.Actions).ToList();

    /// <summary>
    /// The UI once it has settled: the first capture that shows the same as the one before it, or the last one taken when
    /// it doesn't settle in time or <paramref name="jobEnded"/> is canceled first.
    /// </summary>
    public Observation Observe(CancellationToken jobEnded)
    {
        var asked = Stopwatch.StartNew();
        _ = jobEnded.WaitHandle.WaitOne(BeforeTheFirstCapture);
        var seen = Capture();
        while (asked.Elapsed + BetweenCaptures < LongestSettling && !jobEnded.WaitHandle.WaitOne(BetweenCaptures))
        {
            var next = Capture();
            if (next.ShowsTheSameAs(seen))
            {
                return next;
            }

            seen = next;
        }

        return seen;
    }

    public ActionReply Act(JsonElement content)
    {
        if (content.ValueKind != JsonValueKind.Object)
        {
            return ActionReply.Refused("unknown", "Invalid action content");
        }

        var actionType = content.TryGetProperty("action_type", out var type) && type.ValueKind == JsonValueKind.String ? type.GetString()! : "unknown";
        if (!byAction.TryGetValue(actionType, out var modality))
        {
            return ActionReply.Refused(actionType, $"Unsupported action_type: {actionType}");
        }

        if (!content.TryGetProperty("action_inputs", out var inputs) || inputs.ValueKind != JsonValueKind.Object)
        {
            return ActionReply.Refused(actionType, "action_inputs must be an object");
        }

        try
        {
            return modality.Act(actionType, inputs);
        }
        catch (Exception exception) when (exception is not SessionLostException)
        {
            // A Modality answers its own failures; one that slips through must still not end the Recovery.
            return ActionReply.Refused(actionType, $"the action failed ({exception.GetType().Name})");
        }
    }

    public void Release(Action<TraceEventType, string> log)
    {
        foreach (var modality in loaded)
        {
            try
            {
                modality.Release();
            }
            catch (Exception exception)
            {
                log(TraceEventType.Warning, $"The {modality.Name} Modality could not release what it held: {exception.GetType().Name}");
            }
        }
    }

    private Observation Capture()
    {
        var seen = loaded.Select(modality => modality.Observe()).ToList();
        var texts = seen.Select(observation => observation.Text).OfType<string>().ToList();
        return new(texts.Count == 0 ? null : string.Join("\n\n", texts), seen.Select(observation => observation.Jpeg).FirstOrDefault(jpeg => jpeg is not null));
    }
}
