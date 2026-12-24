using System.Activities;
using System.Activities.Tracking;
using System.Collections.Immutable;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

/// <summary>What the element a UiPath UI activity acts on shows now, or null when nobody can tell.</summary>
internal delegate string? ReadElementState(LiveUiPathActivity activity);

// Tells the Event that is running what its UiPath activities do. Workflow tells a participant with no profile about
// every UiPath activity that starts and ends, and only that sees one the author nested in a Try Catch or a Retry Scope.
internal sealed class UiTracker : TrackingParticipant
{
    public static readonly TimeSpan DefaultStateReadLimit = TimeSpan.FromMilliseconds(500);

    private readonly TimeSpan stateReadLimit;
    private readonly Dictionary<string, string?> statesBefore = new();
    private readonly HashSet<Type> missed = new();
    private Activity? root;
    private ForegroundApplication application = () => null;
    private ReadElementState readState = _ => null;
    private Action<Exception> miss = _ => { };
    private (string Id, TaskEvent Event)? watched;
    private LiveUiPathActivity? typing;

    public UiTracker()
        : this(DefaultStateReadLimit)
    {
    }

    public UiTracker(TimeSpan stateReadLimit) => this.stateReadLimit = stateReadLimit;

    public void Follow(Activity root, ForegroundApplication application, ReadElementState readState, Action<Exception> miss) =>
        (this.root, this.application, this.readState, this.miss) = (root, application, readState, miss);

    public string? Application() => application();

    public void Watch(ReparoTask block, TaskEvent? taskEvent)
    {
        watched = taskEvent is null ? null : (block.Id, taskEvent);
        statesBefore.Clear();
        typing = null;
    }

    protected override void Track(TrackingRecord record, TimeSpan timeout)
    {
        if (watched is not var (block, taskEvent))
        {
            return;
        }

        try
        {
            Tell(block, taskEvent, record);
        }
        catch (Exception exception)
        {
            // Workflow aborts a run whose tracking participant throws: whatever breaks as a UiPath activity is read, the
            // author's run goes on. Each kind of break is said once, as a loop would repeat it at every pass.
            if (missed.Add(exception.GetType()))
            {
                miss(exception);
            }
        }
    }

    private void Tell(string block, TaskEvent taskEvent, TrackingRecord record)
    {
        switch (record)
        {
            // Outside a Task nobody is told, and no UiPath activity waits for its element's state to be read.
            case ActivityStateRecord { State: not ActivityStates.Executing } ended when ended.Activity.Id == block:
                watched = null;
                break;
            // The only record Workflow gives before a UiPath activity runs. Its arguments have no values yet.
            case ActivityScheduledRecord { Child: { } child } when DepthOf(child.Id) == DepthOf(block):
                var scheduled = Live(child, ImmutableDictionary<string, object>.Empty);
                if (taskEvent.KindOf(scheduled) == UiPathActivityKind.Action)
                {
                    var stateBefore = StateOf(scheduled);
                    statesBefore[child.InstanceId] = stateBefore;
                    taskEvent.NoticePasswordField(scheduled, stateBefore);
                }

                break;
            case ActivityStateRecord { State: ActivityStates.Executing } started when DepthOf(started.Activity.Id) == DepthOf(block):
                var running = Live(started.Activity, started.Arguments);
                taskEvent.Started(running);
                if (taskEvent.KindOf(running) == UiPathActivityKind.Action && UiPathActivities.TypesText(running))
                {
                    typing = running;
                }

                break;
            // Its element may show only now: a selector the author computes has no value before the UiPath activity runs.
            case FaultPropagationRecord when typing is { } failed:
                typing = null;
                taskEvent.NoticePasswordField(failed, StateOf(failed));
                break;
            case ActivityStateRecord { State: ActivityStates.Closed } closed when DepthOf(closed.Activity.Id) == DepthOf(block):
                Succeeded(taskEvent, closed);
                break;
            default:
                break;
        }
    }

    private void Succeeded(TaskEvent taskEvent, ActivityStateRecord closed)
    {
        var activity = Live(closed.Activity, closed.Arguments);
        var at = new DateTimeOffset(closed.EventTime);
        switch (taskEvent.KindOf(activity))
        {
            case UiPathActivityKind.Action:
                typing = null;
                taskEvent.ActionSucceeded(closed.Activity.Id, activity, statesBefore.GetValueOrDefault(closed.Activity.InstanceId), StateOf(activity), application(), at);
                break;
            case UiPathActivityKind.Read:
                taskEvent.ReadSucceeded(activity, activity.Output(), application(), at);
                break;
            case UiPathActivityKind.Check:
                taskEvent.CheckPassed();
                break;
            case UiPathActivityKind.NotUi:
            default:
                break;
        }
    }

    private LiveUiPathActivity Live(ActivityInfo tracked, IDictionary<string, object> arguments) =>
        new(WorkflowInspectionServices.Resolve(root, tracked.Id), arguments);

    // Workflow numbers the UiPath activities an author placed in one sequence, and those a UiPath activity is built from
    // under that activity's own number, one level deeper. Only the first are the Task's: what a UiPath activity is built
    // from isn't the author's, and would count as more UI actions.
    private static int DepthOf(string activityId) => activityId.Count(character => character == '.');

    private string? StateOf(LiveUiPathActivity activity)
    {
        // A read that never answers keeps its thread, and the run needs those of the pool.
        var reading = Task.Factory.StartNew(() => readState(activity), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            return reading.Wait(stateReadLimit) ? reading.Result : null;
        }
        catch (AggregateException)
        {
            // A state is told to Reparo when it can be read: however the read fails, the author's UiPath activity goes on.
            return null;
        }
    }
}
