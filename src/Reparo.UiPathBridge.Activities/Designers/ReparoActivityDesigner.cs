using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoActivityDesigner : BlockDesigner
{
    public ReparoActivityDesigner()
        : base("A", Color.FromRgb(0x0F, 0x86, 0x86))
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
