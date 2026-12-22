namespace Reparo.UiPathBridge.Core;

// Only a UI failure reaches Reparo, so only it has an error to send.
public sealed record Failure(FailureKind Kind, UiError? Error = null)
{
    public string? EscapedFrom { get; init; }

    public bool CrossedIsolated { get; init; }
}
