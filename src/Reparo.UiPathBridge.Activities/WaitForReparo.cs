using System.Activities;

namespace Reparo.UiPathBridge.Activities;

internal sealed class WaitForReparo : AsyncTaskCodeActivity
{
    public InArgument<Func<CancellationToken, Task>> CallToReparo { get; set; } = new();

    public static ActivityAction<Func<CancellationToken, Task>> Handler()
    {
        var callToReparo = new DelegateInArgument<Func<CancellationToken, Task>>();
        return new() { Argument = callToReparo, Handler = new WaitForReparo { CallToReparo = new(callToReparo) } };
    }

    protected override Task ExecuteAsync(AsyncCodeActivityContext context, CancellationToken cancellationToken) =>
        CallToReparo.Get(context)(cancellationToken);
}
