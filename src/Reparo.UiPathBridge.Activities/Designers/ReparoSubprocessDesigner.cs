using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoSubprocessDesigner : ReparoTaskDesigner
{
    public ReparoSubprocessDesigner()
        : base("S", Color.FromRgb(0x7A, 0x4F, 0xBF), "Drop one Invoke Workflow File here")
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
