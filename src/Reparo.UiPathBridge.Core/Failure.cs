namespace Reparo.UiPathBridge.Core;

// Only a UI failure has a code.
public sealed record Failure(FailureKind Kind, ErrorCode? Code = null);
