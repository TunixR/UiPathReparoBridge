namespace Reparo.UiPathBridge.Core;

public sealed record BlockDefinition(string Id, string Name, Shape Shape, IReadOnlyList<IReadOnlyList<BlockDefinition>> Arms)
{
    public IEnumerable<BlockDefinition> Blocks => Arms.SelectMany(arm => arm).SelectMany(child => child.Blocks.Prepend(child));

    // Sorry: this is O(blocks × depth), because Blocks passes each block up through every level above it. A Process is
    // about three levels deep and this runs about once per run, so in practice it is O(blocks).
    public BlockDefinition? ParentOf(string id) =>
        Blocks.Prepend(this).FirstOrDefault(block => block.Arms.Any(arm => arm.Any(child => child.Id == id)));
}
