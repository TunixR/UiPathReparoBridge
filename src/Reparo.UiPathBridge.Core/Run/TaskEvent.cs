namespace Reparo.UiPathBridge.Core;

/// <summary>One performance of a Task: what its UiPath UI activities did, as they start and succeed.</summary>
public sealed class TaskEvent
{
    private const string PreviousUnavailable = "[Previous state unavailable]";
    private const string CurrentUnavailable = "[Current state unavailable]";

    private readonly HashSet<string> secretTasks;
    private string? actionId;
    private LoggedUiPathActivity? action;
    private bool actionMayHaveFailed;
    private LoggedUiPathActivity? lastRead;

    internal TaskEvent(BlockDefinition activity, BlockDefinition task, string name, HashSet<string> secretTasks) =>
        (Activity, Task, Name, this.secretTasks) = (activity, task, name, secretTasks);

    internal BlockDefinition Activity { get; }

    internal BlockDefinition Task { get; }

    internal string Name { get; }

    internal bool Secret => Task.Secret || secretTasks.Contains(Task.Id);

    internal DateTimeOffset ClosedAt { get; private set; }

    internal Attempt? Attempt { get; private set; }

    internal string? InvokedFile { get; private set; }

    internal LoggedUiPathActivity? Logged => action is null || actionMayHaveFailed ? lastRead : action;

    internal (string First, string Second)? TwoActions { get; private set; }

    // The invoke is what a Subprocess does. Any other Task may invoke a file next to its one UI action.
    public UiPathActivityKind KindOf(IUiPathActivity activity) =>
        Task.Invocation is not null && activity.TypeName == UiPathActivities.InvokeWorkflowFile ? UiPathActivityKind.Action : UiPathActivities.KindOf(activity);

    public void Started(IUiPathActivity activity)
    {
        InvokedFile = activity.TypeName == UiPathActivities.InvokeWorkflowFile ? activity.TextOf(UiPathActivities.WorkflowFileName) : InvokedFile;
        Attempt = KindOf(activity) switch
        {
            UiPathActivityKind.NotUi => Attempt,
            UiPathActivityKind.Check or UiPathActivityKind.Read or UiPathActivityKind.Action => new(UiPathActivities.ActionTypeOf(activity), InputOf(activity)),
        };
    }

    public void NoticePasswordField(IUiPathActivity activity, string? state)
    {
        if (state == UiPathActivities.Masked && UiPathActivities.TypesText(activity))
        {
            secretTasks.Add(Task.Id);
        }
    }

    public void CheckPassed() => Attempt = null;

    public void ReadSucceeded(IUiPathActivity read, string? value, string? application, DateTimeOffset at)
    {
        Attempt = null;
        if (UiPathActivities.MayHaveFailed(read))
        {
            return;
        }

        lastRead = LoggedFrom(read, value ?? "", value ?? "", application, at);
    }

    public void ActionSucceeded(string activityId, IUiPathActivity activity, string? stateBefore, string? stateAfter, string? application, DateTimeOffset at)
    {
        Attempt = null;
        NoticePasswordField(activity, stateAfter);
        var mayHaveFailed = UiPathActivities.MayHaveFailed(activity);
        if (mayHaveFailed && !UiPathActivities.NeverTellsItsFailure(activity))
        {
            return;
        }

        var succeeded = LoggedFrom(activity, stateBefore ?? PreviousUnavailable, stateAfter ?? CurrentUnavailable, application, at);
        if (action is null || actionId == activityId)
        {
            // A Retry Scope may run its action again after it succeeded: the Event logs the last time.
            (actionId, action, actionMayHaveFailed) = (activityId, succeeded, mayHaveFailed);
        }
        else
        {
            TwoActions ??= (action.ActionType, succeeded.ActionType);
        }
    }

    internal void Close(DateTimeOffset at) => ClosedAt = at;

    internal void StartOver() => (actionId, action, lastRead, Attempt, TwoActions) = (null, null, null, null, null);

    private EventText? InputOf(IUiPathActivity activity) => EventText.Of(this, UiPathActivities.InputOf(activity));

    private LoggedUiPathActivity LoggedFrom(IUiPathActivity activity, string previousState, string currentState, string? application, DateTimeOffset at) => new(
        UiPathActivities.ActionTypeOf(activity),
        InputOf(activity),
        UiPathActivities.TargetOf(activity),
        UiPathActivities.GroupOf(activity),
        EventText.Of(this, UiPathActivities.Cut(previousState)),
        EventText.Of(this, UiPathActivities.Cut(currentState)),
        application,
        at);
}

internal sealed record Attempt(string ActionType, EventText? Input);

internal sealed record LoggedUiPathActivity(
    string ActionType,
    EventText? Input,
    string? Target,
    string? Group,
    EventText PreviousState,
    EventText CurrentState,
    string? Application,
    DateTimeOffset At);
