namespace Reparo.UiPathBridge.Core;

public sealed record Done(string RecoveryId, bool ProcessFinished, string? EventId, IReadOnlyList<int> LoopIteration);
