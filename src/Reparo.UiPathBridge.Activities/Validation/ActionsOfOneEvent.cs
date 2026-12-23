using System.Activities;
using System.Activities.Statements;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

/// <summary>
/// The actions that may all succeed in one Event of a Reparo Task, and whether something may still fail once one of them has.
/// A Catch's action doesn't add to its Try's when the Try has nothing after its action: only one of the two then succeeds.
/// </summary>
internal sealed record ActionsOfOneEvent(IReadOnlyList<Activity> Actions, bool MayFailAfterOne)
{
    private static readonly ActionsOfOneEvent None = new(Array.Empty<Activity>(), false);

    public static ActionsOfOneEvent In(Activity? activity) => activity switch
    {
        null => None,
        TryCatch guarded => InTryCatch(guarded),
        _ when activity.Role() == UiPathActivityRole.Wrapper =>
            StepsOf(activity).Aggregate(None, (before, step) => before.Then(step)),
        _ when activity.Kind() == UiPathActivityKind.Action => new(new[] { activity }, false),
        _ => None,
    };

    private static ActionsOfOneEvent InTryCatch(TryCatch guarded)
    {
        var tried = In(guarded.Try);
        var caught = guarded.Steps().Where(step => step != guarded.Try && step != guarded.Finally).Select(In).MaxBy(handler => handler.Actions.Count) ?? None;
        var both = tried.MayFailAfterOne ? tried.Then(caught) : tried.Actions.Count < caught.Actions.Count ? caught : tried;
        return guarded.Finally is null ? both : both.Then(In(guarded.Finally));
    }

    // The Condition of a Retry Scope runs after its body, and may fail.
    private static IEnumerable<ActionsOfOneEvent> StepsOf(Activity wrapper)
    {
        var steps = wrapper.Steps().Where(WrittenActivities.DoesSomething).Select(In);
        return wrapper.GetType().GetProperty("Condition")?.GetValue(wrapper) is ActivityDelegate { Handler: not null } ? steps.Append(None) : steps;
    }

    private ActionsOfOneEvent Then(ActionsOfOneEvent next) => new(Actions.Concat(next.Actions).ToList(), next.MayFailAfterOne || Actions.Any());
}
