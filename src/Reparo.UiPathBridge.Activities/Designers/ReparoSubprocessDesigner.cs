using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoSubprocessDesigner : ReparoTaskDesigner
{
    public ReparoSubprocessDesigner()
        : base(new BlockIcon(Color.FromRgb(0x8A, 0x61, 0xCB))
            .Fill("M2,3 A2,2 0 0 1 4,1 H10 L14,5 V13 A2,2 0 0 1 12,15 H4 A2,2 0 0 1 2,13 Z")
            .Fill("M10,1 L14,5 H10 Z", Color.FromRgb(0xCD, 0xBB, 0xEA))
            .Fill("M6,6 L11,9 L6,12 Z", Colors.White),
            "Drop one Invoke Workflow File here")
    {
    }

    protected override void OnModelItemChanged(object newItem)
    {
        base.OnModelItemChanged(newItem);
        InstrumentedFromFile.Follow(Context);
    }

    private protected override IEnumerable<Badge> Badges() =>
        base.Badges().Prepend(Setting(((ReparoSubprocess)Block).Instrumented ? "Instrumented: its own run" : "Uninstrumented: this Task's failure"));
}
