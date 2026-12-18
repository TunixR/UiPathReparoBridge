namespace Reparo.UiPathBridge.Core;

public sealed record TaskPass(string TaskId, IReadOnlyList<int> Passes);
