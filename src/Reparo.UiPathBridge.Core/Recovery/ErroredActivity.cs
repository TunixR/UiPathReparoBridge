namespace Reparo.UiPathBridge.Core;

internal sealed record ErroredActivity(TaskEvent Event, string RecoveryTask, string? Application, UiError Error);
