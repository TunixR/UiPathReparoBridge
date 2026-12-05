namespace Reparo.UiPathBridge.Core;

public sealed record RecoveryLimits(int ConnectAttempts, TimeSpan SilenceTimeout, TimeSpan Deadline)
{
    public static RecoveryLimits Default { get; } = new(3, TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(600));
}
