using System.Windows;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoWhileDesigner : BlockDesigner
{
    public ReparoWhileDesigner()
        : base(new BlockIcon(BlockIcon.ControlFlow)
            .Line("M13.796,9.553 A6,6 0 1 1 12.915,4.559")
            .Fill("M15,1 V6 H10 Z")
            .Fill("M8,5 L11,8 L8,11 L5,8 Z"))
    {
    }

    private protected override IEnumerable<UIElement> Parts() =>
        base.Parts().Prepend(ExpressionBox.Of(ModelItem, nameof(ReparoWhile.Condition)));

    private protected override IEnumerable<Badge> Badges()
    {
        yield return Setting(((ReparoWhile)Block).CheckFirst ? "Checks before each pass" : "Checks after each pass");
    }
}
