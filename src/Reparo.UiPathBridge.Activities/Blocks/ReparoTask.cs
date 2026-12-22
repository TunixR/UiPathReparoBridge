using System.Activities;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Windows.Markup;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoTaskDesigner))]
[DisplayName("Reparo Task")]
[Description("Holds one action on an application, with the checks around it. Reparo can repair it and continue the run at it.")]
[ContentProperty(nameof(Body))]
public class ReparoTask : ReparoBlock
{
    [Browsable(false)]
    public Activity? Body { get; set; }

    [Category("Reparo")]
    [Description("Whether Reparo may repair a UI failure here. Blank means no.")]
    public InArgument<bool> Recoverable { get; set; } = true;

    [Category("Reparo")]
    [Description("Hides from Reparo what this Task types and reads. A Task that types secure text is always Secret.")]
    public bool Secret { get; set; }

    internal override Shape Shape => Shape.Task;

    internal override IReadOnlyList<BlockArm> Arms => Array.Empty<BlockArm>();

    internal override bool HoldsSecret => Secret || (Body is not null && TypesSecureText(Body));

    protected override void Execute(NativeActivityContext context)
    {
        var (run, ids, variables) = CurrentRun.Of(context);
        run.SetRecoverable(ids.Of(this), Recoverable.Get(context));
        context.GetExtension<UiTracker>().Watch(this, run.EnterTask(ids.Of(this), variables.Read()));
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
        run.CloseTask(ids.Of(this), DateTimeOffset.UtcNow);
    }

    internal static bool ItselfTypesSecureText(Activity activity) =>
        UiPathActivities.TypesSecureText(new LiveUiPathActivity(activity, ImmutableDictionary<string, object>.Empty));

    // Workflow's own list of what each UiPath activity may run: a walk over its properties misses the cases of a Switch or
    // the nodes of a Flowchart, and Reparo would get what is typed there.
    private static bool TypesSecureText(Activity activity) =>
        ItselfTypesSecureText(activity) || WorkflowInspectionServices.GetActivities(activity).Any(TypesSecureText);
}
