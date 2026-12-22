using System.Activities;
using System.Activities.Statements;
using System.Collections;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal static class BlockTree
{
    public static BlockDefinition DefinitionOf(ReparoBlock block, BlockIds ids) =>
        new(
            ids.Of(block),
            block.DisplayName,
            block.Shape,
            block.Arms.Select(arm => new Arm(arm.Body.SelectMany(BlocksIn).Select(child => DefinitionOf(child, ids)).ToList(), arm.Label)).ToList())
        {
            ForEach = block.ForEach,
            Invocation = block.InvocationFrom(ids),
            Secret = block.HoldsSecret,
        };

    public static bool Holds(Activity activity, string blockId, BlockIds ids) =>
        BlocksIn(activity).Any(block => ids.Of(block) == blockId || block.Arms.SelectMany(arm => arm.Body).Any(child => Holds(child, blockId, ids)));

    private static IEnumerable<ReparoBlock> BlocksIn(Activity activity) =>
        activity is ReparoBlock block ? new[] { block } : ChildrenOf(activity).SelectMany(BlocksIn);

    private static IEnumerable<Activity> ChildrenOf(object scope) =>
        scope.GetType().GetProperties()
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
            .SelectMany(property => ActivitiesIn(property.GetValue(scope)));

    private static IEnumerable<Activity> ActivitiesIn(object? value) => value switch
    {
        Activity activity => new[] { activity },
        ActivityDelegate { Handler: { } handler } => new[] { handler },
        Catch handler => ChildrenOf(handler),
        IEnumerable values => values.Cast<object?>().SelectMany(ActivitiesIn),
        _ => Array.Empty<Activity>(),
    };
}
