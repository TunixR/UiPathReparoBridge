using System.Activities;
using System.Runtime.ExceptionServices;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public abstract class ReparoBlock : NativeActivity
{
    private readonly ActivityAction<Func<CancellationToken, Task>> awaitCall = AwaitCall.Handler();
    private readonly Variable<ExceptionDispatchInfo?> failure = new();

    internal abstract Shape Shape { get; }

    internal abstract IReadOnlyList<IEnumerable<Activity>> Arms { get; }

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        metadata.AddImplementationDelegate(awaitCall);
        metadata.AddImplementationVariable(failure);
    }

    protected override void Execute(NativeActivityContext context) => ScheduleNext(context, null);

    private protected abstract Activity? ChildAfter(Activity? ended);

    private protected virtual void ChildFaulted(NativeActivityFaultContext context, Exception exception, ActivityInstance child)
    {
    }

    private protected virtual void Completing(NativeActivityContext context)
    {
    }

    private protected void WaitFor(NativeActivityContext context, Func<CancellationToken, Task> call, CompletionCallback? ended = null) =>
        context.ScheduleAction(awaitCall, call, ended, PassThrough);

    private protected void HoldFailure(NativeActivityFaultContext context, Exception exception, ActivityInstance child, Func<CancellationToken, Task> call)
    {
        context.CancelChild(child);
        context.HandleFault();
        failure.Set(context, ExceptionDispatchInfo.Capture(exception));
        WaitFor(context, call, ChildEnded);
    }

    private void ScheduleNext(NativeActivityContext context, Activity? ended)
    {
        var (run, ids, variables) = CurrentRun.Of(context);
        var step = run.StepFor(ids.Of(this));
        if (step == NextStep.RunNextChild)
        {
            // Known limitation: UiPath's error trace then starts at this block, not at the activity that failed. Workflow
            // keeps the source only of an exception nobody catches, and we catch it so the wait doesn't hold its thread.
            failure.Get(context)?.Throw();
        }

        failure.Set(context, null);
        if (step == NextStep.RunFromStart)
        {
            variables.Write(run.ResumeVariables);
        }

        var child = step switch
        {
            NextStep.RunNextChild => ChildAfter(ended),
            NextStep.RunFromStart => ChildAfter(null),
            NextStep.SkipRest => null,
        };
        if (child is null)
        {
            Completing(context);
        }
        else
        {
            // UiPath calls the Global Exception Handler at every level scheduled without a fault callback, and a Retry
            // there would run a block again behind the Bridge's back.
            context.ScheduleActivity(child, ChildEnded, ChildFaulted);
        }
    }

    private void ChildEnded(NativeActivityContext context, ActivityInstance child)
    {
        // A failed body's Finally may outlast the Recovery.
        if (!context.IsCancellationRequested && context.GetChildren().Count == 0)
        {
            ScheduleNext(context, child.Activity);
        }
    }

    private static void PassThrough(NativeActivityFaultContext context, Exception exception, ActivityInstance child)
    {
    }
}
