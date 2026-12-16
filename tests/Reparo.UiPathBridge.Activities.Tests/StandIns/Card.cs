using System.Activities;

namespace Reparo.UiPathBridge.Activities.Tests;

internal sealed class Card : NativeActivity
{
    private readonly string app;
    private readonly List<string> performed;

    public Card(string app, List<string> performed)
    {
        this.app = app;
        this.performed = performed;
    }

    public ActivityAction Body { get; set; } = new();

    protected override void Execute(NativeActivityContext context)
    {
        performed.Add($"start {app}");
        context.ScheduleAction(Body, (_, _) => performed.Add($"close {app}"));
    }

    protected override void Cancel(NativeActivityContext context)
    {
        performed.Add($"cancel {app}");
        base.Cancel(context);
    }
}
