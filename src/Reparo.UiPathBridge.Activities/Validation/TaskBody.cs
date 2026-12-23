using System.Activities;
using System.Activities.Statements;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal enum BodyPart
{
    Step,
    Block,
    OwnBody,
    Card,
    Invoke,
}

internal sealed record TaskPart(Activity Activity, BodyPart Part, bool InFinally);

/// <summary>The activities in a Reparo Task, without the Sequences and guards around them. An activity that can't be there is not looked into.</summary>
internal sealed record TaskBody(IReadOnlyList<TaskPart> Parts)
{
    public static TaskBody Of(ReparoTask task) => new(task.Body is null ? Array.Empty<TaskPart>() : PartsIn(task.Body, inFinally: false).ToList());

    public IEnumerable<Activity> OfKind(BodyPart kind) => Parts.Where(part => part.Part == kind).Select(part => part.Activity);

    private static IEnumerable<TaskPart> PartsIn(Activity activity, bool inFinally)
    {
        return activity is ReparoBlock ? Only(BodyPart.Block) : activity.Role() switch
        {
            UiPathActivityRole.Comment or UiPathActivityRole.Jump => Array.Empty<TaskPart>(),
            UiPathActivityRole.Wrapper => activity.Steps().SelectMany(step => PartsIn(step, inFinally || (activity as TryCatch)?.Finally == step)),
            UiPathActivityRole.ControlFlow or UiPathActivityRole.Loop => Only(BodyPart.OwnBody),
            UiPathActivityRole.Card => Only(BodyPart.Card),
            UiPathActivityRole.Invoke => Only(BodyPart.Invoke),
            UiPathActivityRole.Step => Only(activity.Steps().Any() ? BodyPart.OwnBody : BodyPart.Step),
        };

        IEnumerable<TaskPart> Only(BodyPart part) => new TaskPart[] { new(activity, part, inFinally) };
    }
}
