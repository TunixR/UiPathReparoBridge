using System.Activities;

namespace Reparo.UiPathBridge.Activities.Tests;

internal sealed class Do : CodeActivity
{
    private readonly Action action;

    public Do(Action action) => this.action = action;

    protected override void Execute(CodeActivityContext context) => action();
}
