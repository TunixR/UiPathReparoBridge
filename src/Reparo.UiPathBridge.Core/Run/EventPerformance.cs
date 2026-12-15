namespace Reparo.UiPathBridge.Core;

/// <summary>What the UiPath UI activities of one Event did in one performance of it, as they start and succeed.</summary>
public sealed class EventPerformance
{
    private const string PreviousUnavailable = "[Previous state unavailable]";
    private const string CurrentUnavailable = "[Current state unavailable]";

    private string? actionId;
    private LoggedUiPathActivity? action;
    private LoggedUiPathActivity? lastRead;

    internal Attempt? Attempt { get; private set; }

    internal LoggedUiPathActivity? Logged => action ?? lastRead;

    internal (string First, string Second)? TwoActions { get; private set; }

    public void Started(IUiPathActivity activity) => Attempt = UiPathActivities.KindOf(activity) switch
    {
        UiPathActivityKind.NotUi => Attempt,
        UiPathActivityKind.Check or UiPathActivityKind.Read or UiPathActivityKind.Action => new(UiPathActivities.ActionTypeOf(activity), UiPathActivities.InputOf(activity)),
    };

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
        if (UiPathActivities.MayHaveFailed(activity))
        {
            return;
        }

        var succeeded = LoggedFrom(activity, stateBefore ?? PreviousUnavailable, stateAfter ?? CurrentUnavailable, application, at);
        if (action is null || actionId == activityId)
        {
            // A Retry Scope may run its action again after it succeeded: the Event logs the last time.
            (actionId, action) = (activityId, succeeded);
        }
        else
        {
            TwoActions ??= (action.ActionType, succeeded.ActionType);
        }
    }

    internal void StartOver() => (actionId, action, lastRead, Attempt, TwoActions) = (null, null, null, null, null);

    private static LoggedUiPathActivity LoggedFrom(IUiPathActivity activity, string previousState, string currentState, string? application, DateTimeOffset at) => new(
        UiPathActivities.ActionTypeOf(activity),
        UiPathActivities.InputOf(activity),
        UiPathActivities.TargetOf(activity),
        UiPathActivities.GroupOf(activity),
        UiPathActivities.Cut(previousState),
        UiPathActivities.Cut(currentState),
        application,
        at);
}

internal sealed record Attempt(string ActionType, string? Input);

internal sealed record LoggedUiPathActivity(
    string ActionType,
    string? Input,
    string? Target,
    string? Group,
    string PreviousState,
    string CurrentState,
    string? Application,
    DateTimeOffset At);
