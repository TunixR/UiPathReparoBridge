using System.Activities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoIfDesigner))]
[DisplayName("Reparo If")]
[Description("Runs its Then arm when the condition is True, and its Else arm when it is False.")]
public sealed class ReparoIf : ReparoBlock
{
    [Category("Reparo")]
    public InArgument<bool> Condition { get; set; } = new();

    [Browsable(false)]
    public Collection<Activity> Then { get; } = new();

    [Browsable(false)]
    public Collection<Activity> Else { get; } = new();

    internal override Shape Shape => Shape.Choice;

    internal override IReadOnlyList<BlockArm> Arms => new BlockArm[] { new(Then, "Then"), new(Else, "Else") };

    internal override (string Property, Activity? Expression)? DecidedBy => (nameof(Condition), Condition?.Expression);

    private protected override int? ConditionArm(NativeActivityContext context) => Condition.Get(context) ? 0 : 1;
}
