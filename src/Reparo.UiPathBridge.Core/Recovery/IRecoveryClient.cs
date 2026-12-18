using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public interface IRecoveryClient
{
    /// <summary>
    /// Serves one Recovery until Reparo ends it. When <paramref name="stopped"/> or <paramref name="killed"/> is canceled,
    /// returns, ending it as Stopped or Killed, and tells Reparo the job ended if Reparo already has the failure.
    /// </summary>
    Task<RecoveryEnd> RecoverAsync(string payload, Modalities modalities, Action<TraceEventType, string> log, CancellationToken stopped, CancellationToken killed);

    Task ReportAsync(string recoveryId, bool success, CancellationToken cancellation);
}
