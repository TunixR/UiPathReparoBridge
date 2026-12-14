using System.Diagnostics;

namespace Reparo.UiPathBridge.Core.Tests;

internal sealed class ScriptedReparo : IRecoveryClient
{
    public RecoveryEnd Answer { get; set; } = new(RecoveryEnding.Unavailable);

    public (TraceEventType Level, string Message)? Says { get; set; }

    public Exception? RecoveryThrows { get; set; }

    public Exception? ReportThrows { get; set; }

    public List<string> Payloads { get; } = new();

    public List<(string RecoveryId, bool Success)> Reports { get; } = new();

    public Task<RecoveryEnd> RecoverAsync(string payload, Modalities modalities, Action<TraceEventType, string> log, CancellationToken cancellation)
    {
        Payloads.Add(payload);
        if (cancellation.IsCancellationRequested)
        {
            return Task.FromCanceled<RecoveryEnd>(cancellation);
        }

        if (Says is { } said)
        {
            log(said.Level, said.Message);
        }

        return RecoveryThrows is null ? Task.FromResult(Answer) : Task.FromException<RecoveryEnd>(RecoveryThrows);
    }

    public Task ReportAsync(string recoveryId, bool success)
    {
        Reports.Add((recoveryId, success));
        return ReportThrows is null ? Task.CompletedTask : Task.FromException(ReportThrows);
    }
}
