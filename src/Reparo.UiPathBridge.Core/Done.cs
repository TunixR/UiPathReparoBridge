namespace Reparo.UiPathBridge.Core;

public sealed record Done(string RecoveryId, bool Success, bool ProcessFinished, string? EventId);
