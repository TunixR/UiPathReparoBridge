namespace Reparo.UiPathBridge.Core;

public sealed record BlockDefinition(string Id, string Name, Shape Shape, IReadOnlyList<Arm> Arms)
{
    public ForEachVariables? ForEach { get; init; }

    public Invocation? Invocation { get; init; }

    public bool Secret { get; init; }

    public IEnumerable<BlockDefinition> Children => Arms.SelectMany(arm => arm.Blocks);

    public IEnumerable<BlockDefinition> Blocks => Children.SelectMany(child => child.Blocks.Prepend(child));

    public IEnumerable<BlockDefinition> Tasks => Blocks.Where(block => block.Shape == Shape.Task);

    public BlockDefinition WithSecretTasks(IReadOnlySet<string> ids) => this with
    {
        Secret = Secret || ids.Contains(Id),
        Arms = Arms.Select(arm => arm with { Blocks = arm.Blocks.Select(block => block.WithSecretTasks(ids)).ToList() }).ToList(),
    };

    /// <summary>
    /// The blocks that hold the block <paramref name="id"/>, outermost first, starting with this one, each with the arm
    /// that holds it. Null when this block doesn't hold it.
    /// </summary>
    public IReadOnlyList<Enclosing>? PathTo(string id)
    {
        for (var arm = 0; arm < Arms.Count; arm++)
        {
            foreach (var child in Arms[arm].Blocks)
            {
                var below = child.Id == id ? Array.Empty<Enclosing>() : child.PathTo(id);
                if (below is not null)
                {
                    return below.Prepend(new Enclosing(this, arm)).ToList();
                }
            }
        }

        return null;
    }
}

public sealed record Arm(IReadOnlyList<BlockDefinition> Blocks, string Label = "");

public sealed record Enclosing(BlockDefinition Block, int Arm);

public sealed record ForEachVariables(string Over, string Item);

public sealed record Invocation(string? WrittenStem, bool Instrumented);

internal static class EnclosingPath
{
    public static IEnumerable<BlockDefinition> Loops(this IEnumerable<Enclosing> path) =>
        path.Select(enclosing => enclosing.Block).Where(block => block.Shape.IsLoop());
}
