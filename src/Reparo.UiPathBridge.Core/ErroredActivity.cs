namespace Reparo.UiPathBridge.Core;

internal sealed record ErroredActivity(BlockDefinition Activity, BlockDefinition Event, Attempt? Attempt, string? Application, UiError Error);
