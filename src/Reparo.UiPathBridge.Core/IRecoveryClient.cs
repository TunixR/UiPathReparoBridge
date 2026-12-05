using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public interface IRecoveryClient
{
    Task<RecoveryEnd> RecoverAsync(string payload, Action<TraceEventType, string> log, CancellationToken cancellation);

    Task ReportAsync(string recoveryId, bool success);
}
