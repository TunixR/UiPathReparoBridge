namespace Reparo.UiPathBridge.Core;

public sealed record BlockDefinition(string Id, string Name, Shape Shape, IReadOnlyList<IReadOnlyList<BlockDefinition>> Arms)
{
    public IEnumerable<BlockDefinition> Blocks => Arms.SelectMany(arm => arm).SelectMany(child => child.Blocks.Prepend(child));
}
