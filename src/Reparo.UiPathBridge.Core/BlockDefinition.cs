namespace Reparo.UiPathBridge.Core;

public sealed record BlockDefinition(string Id, string Name, Shape Shape, IReadOnlyList<IReadOnlyList<BlockDefinition>> Arms)
{
    public IEnumerable<BlockDefinition> Blocks => Arms.SelectMany(arm => arm).SelectMany(child => child.Blocks.Prepend(child));

    public BlockDefinition? ParentOf(string id) =>
        Blocks.Prepend(this).FirstOrDefault(block => block.Arms.Any(arm => arm.Any(child => child.Id == id)));
}
