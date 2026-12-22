using System.Activities;
using System.Activities.Expressions;
using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Markup;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoForEachDesigner))]
[DisplayName("Reparo For Each")]
[Description("Runs the blocks inside once for each item of a list.")]
[ContentProperty(nameof(Body))]
public sealed class ReparoForEach : ReparoBlock
{
    private readonly Variable<int> pass = new();

    [Category("Reparo")]
    [Description("The name of the Variable that holds the list.")]
    public InArgument<IList> Over { get; set; } = new();

    [Category("Reparo")]
    [Description("The name of the Variable that gets each item.")]
    public InArgument<object> Item { get; set; } = new();

    [Browsable(false)]
    public Collection<Activity> Body { get; } = new();

    internal override Shape Shape => Shape.ForEach;

    internal override IReadOnlyList<BlockArm> Arms => new BlockArm[] { new(Body) };

    // A Workflow argument takes its value once, as the block starts, and gives an Out value back only as it ends. Each
    // pass reads the list again, and the item must change during the run, so both go by the Variable's name.
    internal override ForEachVariables ForEach => new(NameIn(Over), NameIn(Item));

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        metadata.AddImplementationVariable(pass);
    }

    private protected override Activity? FirstChild(NativeActivityContext context) => StartPass(context, 0);

    private protected override Activity? ArmEnded(NativeActivityContext context) => StartPass(context, pass.Get(context) + 1);

    private protected override Activity? Enter(NativeActivityContext context, NextStep step) =>
        StartPass(context, step.Pass) is null ? null : base.Enter(context, step);

    private protected override void Completing(NativeActivityContext context)
    {
        var (run, ids, _) = CurrentRun.Of(context);
        run.LeaveLoop(ids.Of(this));
    }

    private static string NameIn(Argument argument) => argument.Expression is ITextExpression expression ? expression.ExpressionText.Trim() : "";

    private Activity? StartPass(NativeActivityContext context, int next)
    {
        var (run, ids, variables) = CurrentRun.Of(context);
        var (over, item) = ForEach;
        if (!variables.Holds(over) || !variables.Holds(item))
        {
            throw new ProcessBugException($"Reparo For Each '{DisplayName}' needs one of the Variables in Over and in Item, and has '{over}' and '{item}'.");
        }

        if (variables.Read(over) is not IList items)
        {
            throw new ProcessBugException($"Reparo For Each '{DisplayName}' goes over '{over}', which is not a list.");
        }

        if (next >= items.Count)
        {
            return null;
        }

        pass.Set(context, next);
        variables.Write(item, items[next]);
        run.EnterPass(ids.Of(this), next);
        return Body.FirstOrDefault();
    }
}
