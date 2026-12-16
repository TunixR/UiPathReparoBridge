using System.Activities;
using System.Collections.ObjectModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoIf : ReparoBlock
{
    public InArgument<bool> Condition { get; set; } = new();

    public Collection<Activity> Then { get; } = new();

    public Collection<Activity> Else { get; } = new();

    internal override Shape Shape => Shape.Choice;

    internal override IReadOnlyList<BlockArm> Arms => new BlockArm[] { new(Then, "Then"), new(Else, "Else") };

    private protected override int? ConditionArm(NativeActivityContext context) => Condition.Get(context) ? 0 : 1;
}
