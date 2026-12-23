using System.Activities;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.ExceptionServices;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Category("Reparo")]
public abstract class ReparoBlock : NativeActivity
{
    private readonly ActivityAction<Func<CancellationToken, Task>> awaitCall = AwaitCall.Handler();
    private readonly Variable<ExceptionDispatchInfo?> failure = new();
    private readonly Variable<int> arm = new();

    protected ReparoBlock()
    {
        DisplayName = TypeDescriptor.GetAttributes(this).OfType<DisplayNameAttribute>().Single().DisplayName;
        Constraints.Add(ValidationRun.Constraint());
    }

    internal abstract Shape Shape { get; }

    internal abstract IReadOnlyList<BlockArm> Arms { get; }

    internal IEnumerable<Activity> Children => Arms.SelectMany(arm => arm.Body);

    internal virtual ForEachVariables? ForEach => null;

    internal virtual (string Property, Activity? Expression)? DecidedBy => null;

    internal virtual bool HoldsSecret => false;

    internal virtual Invocation? InvocationFrom(BlockIds ids) => null;

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        metadata.AddImplementationDelegate(awaitCall);
        metadata.AddImplementationVariable(failure);
        metadata.AddImplementationVariable(arm);
    }

    protected override void Execute(NativeActivityContext context) => ScheduleNext(context, null);

    private protected virtual int? ConditionArm(NativeActivityContext context) => null;

    private protected virtual Activity? FirstChild(NativeActivityContext context)
    {
        var picked = ConditionArm(context) ?? 0;
        arm.Set(context, picked);
        return Arms[picked].Body.FirstOrDefault();
    }

    private protected virtual Activity? ArmEnded(NativeActivityContext context) => null;

    private protected virtual Activity? Enter(NativeActivityContext context, NextStep step)
    {
        var ids = CurrentRun.Of(context).Ids;
        arm.Set(context, step.Arm);
        return Arms[step.Arm].Body.First(child => BlockTree.Holds(child, step.TargetTaskId!, ids));
    }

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

    private protected virtual Activity? ChildAfter(NativeActivityContext context, Activity ended)
    {
        var body = Arms[arm.Get(context)].Body;
        return body.ElementAtOrDefault(body.IndexOf(ended) + 1) ?? ArmEnded(context);
    }

    private void ScheduleNext(NativeActivityContext context, Activity? ended)
    {
        var (run, ids, variables) = CurrentRun.Of(context);
        var step = run.StepFor(ids.Of(this), ConditionArm(context));
        if (step.Kind == StepKind.RunNextChild)
        {
            // Known limitation: UiPath's error trace then starts at this block, not at the activity that failed. Workflow
            // keeps the source only of an exception nobody catches, and we catch it so the wait doesn't hold its thread.
            failure.Get(context)?.Throw();
        }

        failure.Set(context, null);
        if (step.Kind is StepKind.Enter or StepKind.RunFromStart)
        {
            variables.Write(run.ResumeVariables);
        }

        var child = step.Kind switch
        {
            StepKind.RunNextChild => ended is null ? FirstChild(context) : ChildAfter(context, ended),
            StepKind.Enter => Enter(context, step),
            StepKind.RunFromStart => FirstChild(context),
            StepKind.SkipRest => null,
            StepKind.NextPass => ArmEnded(context),
        };
        if (child is null)
        {
            Completing(context);
        }
        else
        {
            Schedule(context, child);
        }
    }

    // UiPath calls the Global Exception Handler at every level scheduled without a fault callback, and a Retry there
    // would run a block again behind the Bridge's back.
    private protected virtual void Schedule(NativeActivityContext context, Activity child) =>
        context.ScheduleActivity(child, ChildEnded, ChildFaulted);

    private protected virtual void Canceled(NativeActivityContext context)
    {
    }

    private protected void ChildEnded(NativeActivityContext context, ActivityInstance child)
    {
        // A failed body's Finally may outlast the Recovery.
        if (context.GetChildren().Count > 0)
        {
            return;
        }

        if (context.IsCancellationRequested)
        {
            Canceled(context);
        }
        else
        {
            ScheduleNext(context, child.Activity);
        }
    }

    private static void PassThrough(NativeActivityFaultContext context, Exception exception, ActivityInstance child)
    {
    }
}

internal sealed record BlockArm(IList<Activity> Body, string Label = "")
{
    public static string LabelOfCase(object? value) => $"Case {Convert.ToString(value, CultureInfo.InvariantCulture)}";
}
