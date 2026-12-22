using System.Windows;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoIfDesigner : BlockDesigner
{
    public ReparoIfDesigner()
        : base(new BlockIcon(BlockIcon.ControlFlow)
            .Fill("M8,0 L12,4 L8,8 L4,4 Z")
            .Line("M8,6 V8 M3,11 V9 A1,1 0 0 1 4,8 H12 A1,1 0 0 1 13,9 V11")
            .Fill("M1,10 H5 A1,1 0 0 1 6,11 V15 A1,1 0 0 1 5,16 H1 A1,1 0 0 1 0,15 V11 A1,1 0 0 1 1,10 Z")
            .Line("M11.5,11 H14.5 A0.5,0.5 0 0 1 15,11.5 V14.5 A0.5,0.5 0 0 1 14.5,15 H11.5 A0.5,0.5 0 0 1 11,14.5 V11.5 A0.5,0.5 0 0 1 11.5,11 Z"))
    {
    }

    private protected override IEnumerable<UIElement> Parts() =>
        base.Parts().Prepend(ExpressionBox.Of(ModelItem, nameof(ReparoIf.Condition)));
}
