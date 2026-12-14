using System.Activities;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoActivity : ReparoContainer
{
    public InArgument<bool> Recoverable { get; set; } = true;

    protected override void Execute(NativeActivityContext context)
    {
        var (run, ids, _) = CurrentRun.Of(context);
        run.SetRecoverable(ids.Of(this), Recoverable.Get(context));
        base.Execute(context);
    }
}
