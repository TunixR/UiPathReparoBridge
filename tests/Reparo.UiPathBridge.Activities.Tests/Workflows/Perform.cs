using System.Activities;
using System.Activities.Expressions;
using System.Linq.Expressions;

namespace Reparo.UiPathBridge.Activities.Tests;

internal sealed class Perform : CodeActivity
{
    private readonly Action<string> perform;

    public Perform(Expression<Func<ActivityContext, string>> what, Action<string> perform)
    {
        What = new LambdaValue<string>(what);
        this.perform = perform;
    }

    public InArgument<string> What { get; }

    protected override void Execute(CodeActivityContext context) => perform(What.Get(context));
}
