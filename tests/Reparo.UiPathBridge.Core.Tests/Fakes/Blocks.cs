namespace Reparo.UiPathBridge.Core.Tests;

internal static class Blocks
{
    public static BlockDefinition Sequence(string id, string name, params BlockDefinition[] children) =>
        new(id, name, Shape.Sequence, new[] { new Arm(children) });

    public static BlockDefinition Event(string id, string name) => new(id, name, Shape.Event, Array.Empty<Arm>());

    public static BlockDefinition If(string id, string name, BlockDefinition[] then, BlockDefinition[] otherwise) =>
        new(id, name, Shape.Choice, new[] { new Arm(then, "Then"), new Arm(otherwise, "Else") });

    public static BlockDefinition ForEach(string id, string name, string over, string item, params BlockDefinition[] body) =>
        new(id, name, Shape.Loop, new[] { new Arm(body) }) { ForEach = new(over, item) };
}
