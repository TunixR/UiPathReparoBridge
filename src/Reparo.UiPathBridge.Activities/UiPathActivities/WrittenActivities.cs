using System.Activities;
using System.Activities.Statements;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

/// <summary>What a UiPath activity is and holds, in the workflow file the author wrote.</summary>
internal static class WrittenActivities
{
    public static UiPathActivityRole Role(this Activity activity) => UiPathActivities.RoleOf(LiveUiPathActivity.AsWritten(activity));

    public static UiPathActivityKind Kind(this Activity activity) => UiPathActivities.KindOf(LiveUiPathActivity.AsWritten(activity));

    /// <summary>The activities it runs, without the empty Sequence that UiPath puts in a scope to drop activities in.</summary>
    public static IReadOnlyList<Activity> Steps(this Activity activity) =>
        BlockTree.ChildrenOf(activity).Where(child => child is not Sequence { Activities.Count: 0 }).ToList();

    /// <summary>Whether it is more than a comment, or a Sequence with nothing else in it.</summary>
    public static bool DoesSomething(this Activity activity) =>
        activity is Sequence sequence ? sequence.Activities.Any(DoesSomething) : activity.Role() != UiPathActivityRole.Comment;

    /// <summary>Whether it chooses, repeats or runs at once what it holds. A Check App State does when it has an arm.</summary>
    public static bool Branches(this Activity activity) =>
        activity.Role() is UiPathActivityRole.ControlFlow or UiPathActivityRole.Loop || (activity.Kind() == UiPathActivityKind.Check && activity.Steps().Any());

    /// <summary>Whether it stays open around what it holds, as a card does, and more than groups or guards it.</summary>
    public static bool IsScope(this Activity activity) =>
        activity.Role() == UiPathActivityRole.Card || (activity.Role() == UiPathActivityRole.Step && activity.Steps().Any());
}
