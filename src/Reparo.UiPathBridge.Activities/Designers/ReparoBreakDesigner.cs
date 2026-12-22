namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoBreakDesigner : ReparoJumpDesigner
{
    public ReparoBreakDesigner()
        : base(new BlockIcon(BlockIcon.ControlFlow)
            .Line("M10.214,11.83 A5,5 0 1 1 10.214,4.17")
            .Line("M6,8 H12.5")
            .Fill("M12,4.5 L15.5,8 L12,11.5 Z"),
            "Leaves")
    {
    }
}
