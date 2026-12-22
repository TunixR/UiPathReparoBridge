using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoActivityDesigner : BlockDesigner
{
    public ReparoActivityDesigner()
        : base(new BlockIcon(Color.FromRgb(0x0E, 0x84, 0x84))
            .Line("M3.5,2 H12.5 A1.5,1.5 0 0 1 14,3.5 V12.5 A1.5,1.5 0 0 1 12.5,14 H3.5 A1.5,1.5 0 0 1 2,12.5 V3.5 A1.5,1.5 0 0 1 3.5,2 Z")
            .Fill("M4.5,4 H6.5 A0.5,0.5 0 0 1 7,4.5 V6.5 A0.5,0.5 0 0 1 6.5,7 H4.5 A0.5,0.5 0 0 1 4,6.5 V4.5 A0.5,0.5 0 0 1 4.5,4 Z")
            .Fill("M8,4.75 H12 V6.25 H8 Z")
            .Fill("M4.5,9 H6.5 A0.5,0.5 0 0 1 7,9.5 V11.5 A0.5,0.5 0 0 1 6.5,12 H4.5 A0.5,0.5 0 0 1 4,11.5 V9.5 A0.5,0.5 0 0 1 4.5,9 Z")
            .Fill("M8,9.75 H12 V11.25 H8 Z"))
    {
    }

    private protected override IEnumerable<Badge> Badges()
    {
        var activity = (ReparoActivity)Block;
        var recoveryTask = LiveUiPathActivity.WrittenIn(activity.RecoveryTask?.Expression);
        return string.IsNullOrWhiteSpace(recoveryTask)
            ? RecoverableBadge(activity.Recoverable)
            : RecoverableBadge(activity.Recoverable).Append(Setting($"Recovery task: {recoveryTask}"));
    }
}
