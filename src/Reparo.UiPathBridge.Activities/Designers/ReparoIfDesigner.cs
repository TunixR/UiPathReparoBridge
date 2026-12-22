using System.Windows;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoIfDesigner : BlockDesigner
{
    public ReparoIfDesigner()
        : base("If", BlockIcon.ControlFlow)
    {
    }

    private protected override IEnumerable<UIElement> Parts() =>
        base.Parts().Prepend(ExpressionBox.Of(ModelItem, nameof(ReparoIf.Condition)));
}
