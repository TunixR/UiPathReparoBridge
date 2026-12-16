using System.Activities;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoEvent : ReparoBlock
{
    public Activity? Body { get; set; }

    public InArgument<bool> Recoverable { get; set; } = true;

    internal override Shape Shape => Shape.Event;

    internal override IReadOnlyList<BlockArm> Arms => Array.Empty<BlockArm>();

    protected override void Execute(NativeActivityContext context)
    {
        var (run, ids, variables) = CurrentRun.Of(context);
        run.SetRecoverable(ids.Of(this), Recoverable.Get(context));
        context.GetExtension<UiTracker>().Watch(this, run.EnterEvent(variables.Read()));
        base.Execute(context);
    }

    private protected override Activity? FirstChild(NativeActivityContext context) => Body;

    private protected override Activity? ChildAfter(NativeActivityContext context, Activity ended) => null;

    private protected override void ChildFaulted(NativeActivityFaultContext context, Exception exception, ActivityInstance child)
    {
        var (run, ids, _) = CurrentRun.Of(context);
        if (FailureTypes.Of(exception) is { } failure && run.RecoveryOf(ids.Of(this), failure, context.GetExtension<UiTracker>().Application()) is { } recovery)
        {
            HoldFailure(context, exception, child, recovery);
        }
    }

    private protected override void Completing(NativeActivityContext context)
    {
        var (run, ids, _) = CurrentRun.Of(context);
        run.CloseEvent(ids.Of(this), DateTimeOffset.UtcNow);
    }
}
