namespace Reparo.UiPathBridge.Core.Tests;

internal static class Blocks
{
    public static BlockDefinition Sequence(string id, string name, params BlockDefinition[] children) =>
        new(id, name, Shape.Sequence, new[] { new Arm(children) });

    public static BlockDefinition Task(string id, string name, bool secret = false) => new(id, name, Shape.Task, Array.Empty<Arm>()) { Secret = secret };

    public static BlockDefinition Subprocess(string id, string name, string? file, bool instrumented = false) =>
        new(id, name, Shape.Task, Array.Empty<Arm>()) { Invocation = new(file, instrumented) };

    public static BlockDefinition If(string id, string name, BlockDefinition[] then, BlockDefinition[] otherwise) =>
        new(id, name, Shape.Choice, new[] { new Arm(then, "Then"), new Arm(otherwise, "Else") });

    public static BlockDefinition ForEach(string id, string name, string over, string item, params BlockDefinition[] body) =>
        new(id, name, Shape.ForEach, new[] { new Arm(body) }) { ForEach = new(over, item) };

    public static BlockDefinition While(string id, string name, params BlockDefinition[] body) =>
        new(id, name, Shape.While, new[] { new Arm(body) });

    public static BlockDefinition Switch(string id, string name, params (string Label, BlockDefinition[] Blocks)[] arms) =>
        new(id, name, Shape.Switch, arms.Select(arm => new Arm(arm.Blocks, arm.Label)).ToList());

    public static BlockDefinition Break(string id) => new(id, "Break", Shape.Break, Array.Empty<Arm>());

    public static BlockDefinition Continue(string id) => new(id, "Continue", Shape.Continue, Array.Empty<Arm>());

    public static BlockDefinition DoWhile(string id, string name, params BlockDefinition[] body) =>
        new(id, name, Shape.DoWhile, new[] { new Arm(body) });
}
