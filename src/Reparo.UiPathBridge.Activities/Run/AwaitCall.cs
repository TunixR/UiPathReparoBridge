using System.Activities;

namespace Reparo.UiPathBridge.Activities;

internal sealed class AwaitCall : AsyncTaskCodeActivity
{
    public InArgument<Func<CancellationToken, Task>> Call { get; set; } = new();

    public static ActivityAction<Func<CancellationToken, Task>> Handler()
    {
        var call = new DelegateInArgument<Func<CancellationToken, Task>>();
        return new() { Argument = call, Handler = new AwaitCall { Call = new(call) } };
    }

    protected override Task ExecuteAsync(AsyncCodeActivityContext context, CancellationToken cancellationToken) =>
        Call.Get(context)(cancellationToken);
}
