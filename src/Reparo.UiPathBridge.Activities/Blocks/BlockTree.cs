using System.Activities;
using System.Activities.Expressions;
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
        BlocksIn(activity).Any(block => ids.Of(block) == blockId || block.Children.Any(child => Holds(child, blockId, ids)));

    public static IEnumerable<ReparoBlock> BlocksIn(Activity activity) =>
        activity is ReparoBlock block ? new[] { block } : ChildrenOf(activity).SelectMany(BlocksIn);

    /// <summary>The activities <paramref name="activity"/> runs, as the author sees them: none of its expressions, and nothing they disabled.</summary>
    public static IEnumerable<Activity> ChildrenOf(Activity activity) =>
        activity.Role() == UiPathActivityRole.Comment ? Array.Empty<Activity>() : HeldBy(activity, new(ReferenceEqualityComparer.Instance));

    /// <summary>What each property that can be read holds.</summary>
    public static IEnumerable<object?> ValuesOf(object holder) =>
        holder.GetType().GetProperties()
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
            .Select(property => property.GetValue(holder));

    // The nodes of a Flowchart and the states of a State Machine lead back to each other.
    private static IEnumerable<Activity> HeldBy(object holder, HashSet<object> seen) =>
        seen.Add(holder) ? ValuesOf(holder).SelectMany(value => ActivitiesIn(value, seen)) : Array.Empty<Activity>();

    private static IEnumerable<Activity> ActivitiesIn(object? value, HashSet<object> seen) => value switch
    {
        Activity activity => IsExpression(activity) ? Array.Empty<Activity>() : new[] { activity },
        ActivityDelegate { Handler: { } handler } @delegate => GivesAValue(@delegate) ? Array.Empty<Activity>() : new[] { handler },
        Catch or FlowNode or PickBranch or State or Transition => HeldBy(value, seen),
        { } when IsCaseOfASwitch(value.GetType()) => HeldBy(value, seen),
        IEnumerable values => values.Cast<object?>().SelectMany(held => ActivitiesIn(held, seen)),
        _ => Array.Empty<Activity>(),
    };

    private static bool IsCaseOfASwitch(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>);

    private static bool IsExpression(Activity activity) =>
        activity is ITextExpression || activity.GetType().Namespace == typeof(Literal<>).Namespace;

    // An ActivityFunc, such as the condition of a Retry Scope or the engine of an OCR activity. They share no base type.
    private static bool GivesAValue(ActivityDelegate @delegate) => @delegate.GetType().GetProperty(nameof(ActivityFunc<object>.Result)) is not null;
}
