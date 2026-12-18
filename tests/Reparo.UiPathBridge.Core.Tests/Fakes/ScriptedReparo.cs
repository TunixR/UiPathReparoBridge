using System.Diagnostics;

namespace Reparo.UiPathBridge.Core.Tests;

internal sealed class ScriptedReparo : IRecoveryClient
{
    public RecoveryEnd Answer { get; set; } = new(RecoveryEnding.Unavailable);

    public (TraceEventType Level, string Message)? Says { get; set; }

    public Exception? RecoveryThrows { get; set; }

    public bool WaitsUntilEnded { get; set; }

    public bool ReportHangs { get; set; }

    public Exception? ReportThrows { get; set; }

    public List<string> Payloads { get; } = new();

    public List<(string RecoveryId, bool Success)> Reports { get; } = new();

    public Task<RecoveryEnd> RecoverAsync(string payload, Modalities modalities, Action<TraceEventType, string> log, CancellationToken stopped, CancellationToken killed)
    {
        Payloads.Add(payload);
        if (killed.IsCancellationRequested)
        {
            return Task.FromCanceled<RecoveryEnd>(killed);
        }

        if (WaitsUntilEnded)
        {
            return EndedAsync(stopped, killed);
        }

        if (Says is { } said)
        {
            log(said.Level, said.Message);
        }

        return RecoveryThrows is null ? Task.FromResult(Answer) : Task.FromException<RecoveryEnd>(RecoveryThrows);
    }

    private static async Task<RecoveryEnd> EndedAsync(CancellationToken stopped, CancellationToken killed)
    {
        using var either = CancellationTokenSource.CreateLinkedTokenSource(stopped, killed);
        await Task.Delay(Timeout.Infinite, either.Token).ContinueWith(_ => { }, TaskScheduler.Default);
        return new(killed.IsCancellationRequested ? RecoveryEnding.Killed : RecoveryEnding.Stopped);
    }

    public Task ReportAsync(string recoveryId, bool success, CancellationToken cancellation)
    {
        Reports.Add((recoveryId, success));
        if (ReportHangs)
        {
            return Task.Delay(Timeout.Infinite, cancellation);
        }

        return ReportThrows is null ? Task.CompletedTask : Task.FromException(ReportThrows);
    }
}
