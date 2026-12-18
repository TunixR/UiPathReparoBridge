using System.Activities;

namespace Reparo.UiPathBridge.Activities.Tests;

internal sealed class Gives<T> : CodeActivity<T>
{
    private readonly Func<T> value;

    public Gives(Func<T> value) => this.value = value;

    protected override T Execute(CodeActivityContext context) => value();
}
