namespace Reparo.UiPathBridge.Core;

internal sealed record LoggedEvent(BlockDefinition Activity, BlockDefinition Event, LoggedUiPathActivity? Did, DateTimeOffset ClosedAt);
