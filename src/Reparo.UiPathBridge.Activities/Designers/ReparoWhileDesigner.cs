using System.Windows;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoWhileDesigner : BlockDesigner
{
    public ReparoWhileDesigner()
        : base("W", BlockIcon.ControlFlow)
    {
    }

    private protected override IEnumerable<UIElement> Parts() =>
        base.Parts().Prepend(ExpressionBox.Of(ModelItem, nameof(ReparoWhile.Condition)));

    private protected override IEnumerable<Badge> Badges()
    {
        yield return Setting(((ReparoWhile)Block).CheckFirst ? "Checks before each pass" : "Checks after each pass");
    }
}
