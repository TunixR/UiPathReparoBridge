using System.Activities;

namespace Reparo.UiPathBridge.Activities.Tests;

internal sealed class Awaits : AsyncTaskCodeActivity
{
    private readonly Func<CancellationToken, Task> wait;

    public Awaits(Func<CancellationToken, Task> wait) => this.wait = wait;

    // Workflow aborts the whole run when an activity throws as it is canceled, so a canceled wait ends quietly.
    protected override async Task ExecuteAsync(AsyncCodeActivityContext context, CancellationToken cancellationToken)
    {
        try
        {
            await wait(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }
}
