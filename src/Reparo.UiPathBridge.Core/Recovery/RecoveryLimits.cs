namespace Reparo.UiPathBridge.Core;

public sealed record RecoveryLimits(int ConnectAttempts, TimeSpan SilenceTimeout, TimeSpan? Deadline);
