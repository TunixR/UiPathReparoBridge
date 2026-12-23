using System.Activities;
using System.Activities.Expressions;
using System.ComponentModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoSubprocessDesigner))]
[DisplayName("Reparo Subprocess")]
[Description("Holds one Invoke Workflow File, which runs another workflow file.")]
public sealed class ReparoSubprocess : ReparoTask
{
    [Category("Reparo")]
    [Description("Whether the invoked file has a Reparo Process of its own. Set from the file when you choose one by its path.")]
    public bool Instrumented { get; set; }

    // A path the author computes is known only once the invoke runs.
    internal string? WrittenPath =>
        Body?.GetType().GetProperty(UiPathActivities.WorkflowFileName)?.GetValue(Body) is Argument { Expression: Literal<string> { Value: { } path } } ? path : null;

    /// <summary>Whether the file it invokes has a Reparo Process, or null when its path is an expression or it can't be read.</summary>
    internal bool? FileHoldsReparoProcess(string projectDirectory) =>
        WrittenPath is { } path ? new WorkflowFile(projectDirectory, path.Trim()).HoldsReparoProcess() : null;

    internal override Invocation InvocationFrom(BlockIds ids) => new(WrittenPath is { } path ? ids.StemOf(path) : null, Instrumented);
}
