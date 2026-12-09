using System.Diagnostics;
using System.Text.Json;
using Reparo.UiPathBridge.Core.Vision;

namespace Reparo.UiPathBridge.Core;

public delegate Modalities StartModalities(Action<TraceEventType, string> log);

/// <summary>The Modalities a Robot serves one Recovery with, most preferred first.</summary>
public sealed class Modalities
{
    private const string Vision = "vision";
    private const string Coordinates = "coordinates";
    private static readonly JsonElement NoInputs = JsonDocument.Parse("{}").RootElement;

    private readonly IReadOnlyList<IModality> loaded;

    public Modalities(params IModality[] loaded)
    {
        this.loaded = loaded;
    }

    public IReadOnlyList<string> Names => loaded.Select(modality => modality.Name).ToList();

    public byte[] Screenshot() =>
        loaded.FirstOrDefault(modality => modality.Name == Vision) is { } vision ? vision.Observe() : Jpeg.Blank(1, 1);

    /// <summary>
    /// Performs one Recovery action through the Modality that aims it: by its <c>target.by</c>, by coordinates for a bare
    /// box, or the most preferred one for an action with no target.
    /// </summary>
    public ActionReply Act(JsonElement content, CancellationToken cancellation)
    {
        if (content.ValueKind != JsonValueKind.Object)
        {
            return ActionReply.Refused("unknown", "Invalid action content");
        }

        var actionType = content.TryGetProperty("action_type", out var type) && type.ValueKind == JsonValueKind.String ? type.GetString()! : "unknown";
        var inputs = content.TryGetProperty("action_inputs", out var given) ? given : NoInputs;
        if (inputs.ValueKind != JsonValueKind.Object)
        {
            return ActionReply.Refused(actionType, "action_inputs must be an object");
        }

        var kind = TargetKindOf(inputs);
        var modality = kind is null ? (loaded.Count > 0 ? loaded[0] : null) : loaded.FirstOrDefault(candidate => candidate.Aims(kind));
        if (modality is null)
        {
            return ActionReply.Refused(actionType, kind is null ? "this robot has no Modality" : $"{kind} targeting not supported by this robot");
        }

        try
        {
            return modality.Act(actionType, inputs, cancellation);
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

    private static string? TargetKindOf(JsonElement inputs) =>
        inputs.TryGetProperty("target", out var target) && target.ValueKind == JsonValueKind.Object
            && target.TryGetProperty("by", out var by) && by.ValueKind == JsonValueKind.String
            ? by.GetString()
            : inputs.TryGetProperty("start_box", out _) ? Coordinates : null;
}
