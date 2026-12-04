using System.Activities;

namespace Reparo.UiPathBridge.Activities;

internal sealed class Wait : AsyncTaskCodeActivity
{
    public InArgument<Func<CancellationToken, Task>> Work { get; set; } = new();

    public static ActivityAction<Func<CancellationToken, Task>> Handler()
    {
        var work = new DelegateInArgument<Func<CancellationToken, Task>>();
        return new() { Argument = work, Handler = new Wait { Work = new(work) } };
    }

    protected override Task ExecuteAsync(AsyncCodeActivityContext context, CancellationToken cancellationToken) =>
        Work.Get(context)(cancellationToken);
}
