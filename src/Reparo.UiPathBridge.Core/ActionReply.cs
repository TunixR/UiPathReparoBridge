using System.Text.Json.Serialization;

namespace Reparo.UiPathBridge.Core;

public sealed record ActionReply(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("action_type")] string ActionType,
    [property: JsonPropertyName("error"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error = null)
{
    public static ActionReply Done(string actionType) => new(true, actionType);

    public static ActionReply Refused(string actionType, string reason) => new(false, actionType, reason);
}
