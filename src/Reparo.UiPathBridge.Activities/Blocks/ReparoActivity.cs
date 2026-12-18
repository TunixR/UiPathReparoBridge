using System.Activities;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoActivity : ReparoContainer
{
    public InArgument<bool> Recoverable { get; set; } = true;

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
