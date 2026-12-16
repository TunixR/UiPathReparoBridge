namespace Reparo.UiPathBridge.Core;

internal sealed record LoggedEvent(BlockDefinition Activity, BlockDefinition Event, string EventName, LoggedUiPathActivity? Did, DateTimeOffset ClosedAt);
