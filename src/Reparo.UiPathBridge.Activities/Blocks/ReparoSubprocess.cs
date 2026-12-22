using System.Activities;
using System.Activities.Expressions;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoSubprocess : ReparoTask
{
    public bool Instrumented { get; set; }

    // A path the author computes is known only once the invoke runs.
    private string? WrittenPath =>
        Body?.GetType().GetProperty(UiPathActivities.WorkflowFileName)?.GetValue(Body) is Argument { Expression: Literal<string> { Value: { } path } } ? path : null;

    internal override Invocation InvocationFrom(BlockIds ids) => new(WrittenPath is { } path ? ids.StemOf(path) : null, Instrumented);
}
