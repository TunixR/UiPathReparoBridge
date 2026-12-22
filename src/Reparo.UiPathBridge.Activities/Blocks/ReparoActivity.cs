using System.Activities;
using System.ComponentModel;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoActivityDesigner))]
[DisplayName("Reparo Activity")]
[Description("Holds the Tasks that together reach one part of the goal.")]
public sealed class ReparoActivity : ReparoContainer
{
    [Category("Reparo")]
    [Description("Whether Reparo may repair a UI failure here. Blank means no.")]
    public InArgument<bool> Recoverable { get; set; } = true;

    [Category("Reparo")]
    [Description("What the Activity must achieve, in words. Blank: the Activity's name. Experimental: Reparo doesn't use it yet.")]
    public InArgument<string> RecoveryTask { get; set; } = new();

    protected override void Execute(NativeActivityContext context)
    {
        var (run, ids, _) = CurrentRun.Of(context);
        run.EnterActivity(ids.Of(this));
        run.SetRecoverable(ids.Of(this), Recoverable.Get(context));
        run.SetRecoveryTask(ids.Of(this), RecoveryTask.Get(context));
        base.Execute(context);
    }
}
