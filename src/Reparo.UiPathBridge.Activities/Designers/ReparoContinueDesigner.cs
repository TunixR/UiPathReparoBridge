namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoContinueDesigner : ReparoJumpDesigner
{
    public ReparoContinueDesigner()
        : base(new BlockIcon(BlockIcon.ControlFlow)
            .Fill("M2,2.5 L11,8 L2,13.5 Z")
            .Fill("M12,3 H14 V13 H12 Z"),
            "Next pass of")
    {
    }
}
