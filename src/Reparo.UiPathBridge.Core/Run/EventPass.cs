namespace Reparo.UiPathBridge.Core;

public sealed record EventPass(string EventId, IReadOnlyList<int> Passes);
