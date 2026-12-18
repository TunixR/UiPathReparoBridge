namespace Reparo.UiPathBridge.Core;

internal sealed record ErroredActivity(BlockDefinition Activity, string RecoveryTask, BlockDefinition Event, string EventName, Attempt? Attempt, string? Application, UiError Error);
