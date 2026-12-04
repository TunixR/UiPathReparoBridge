namespace Reparo.UiPathBridge.Core;

public interface IRecoveryClient
{
    Task<Done?> RecoverAsync(string payload, CancellationToken cancellation);

    Task ReportAsync(string recoveryId, bool success);
}
