namespace Reparo.UiPathBridge.Core;

public sealed record BlockDefinition(string Id, string Name, Shape Shape, IReadOnlyList<IReadOnlyList<BlockDefinition>> Arms);
