using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public sealed class Run
{
    private const string CaseId = "1";
    private readonly BlockDefinition process;
    private readonly IRecoveryClient? reparo;
    private readonly StartModalities startModalities;
    private readonly Action<TraceEventType, string> log;
    private readonly HashSet<string> notRecoverable = new();
    private bool handedOver;
    private RecoveryEnd? recovery;
    private ResumePoint? resumePoint;
    private bool continued;

    public Run(BlockDefinition process, IRecoveryClient? reparo, StartModalities startModalities, Action<TraceEventType, string> log)
    {
        this.process = process;
        this.reparo = reparo;
        this.startModalities = startModalities;
        this.log = log;
    }

    public Func<CancellationToken, Task>? RecoveryOf(string eventId, Failure failure)
    {
        // The definition doesn't look inside every UiPath activity, such as a Switch.
        if (reparo is null || process.ParentOf(eventId) is not { } activity)
        {
            return null;
        }

        if (RefusalOf(failure, activity, eventId) is { } refusal)
        {
            RecoveryLog(activity, eventId)(TraceEventType.Information, $"Not handed to Reparo: {refusal}");
            return null;
        }

        // Only a UI failure gets past the refusals, and every UI failure has its error.
        var error = failure.Error!;
        handedOver = true;
        return cancellation => RecoverAsync(reparo, activity, eventId, error, cancellation);
    }

    // An Activity or Event says so each time it starts, since its expression may give another answer in another pass.
    public void SetRecoverable(string blockId, bool recoverable)
    {
        if (recoverable)
        {
            notRecoverable.Remove(blockId);
        }
        else
        {
            notRecoverable.Add(blockId);
        }
    }

    public NextStep StepFor(string blockId)
    {
        if (resumePoint is null)
        {
            return NextStep.RunNextChild;
        }

        if (resumePoint.EventId != blockId)
        {
            return NextStep.SkipRest;
        }

        resumePoint = null;
        return NextStep.RunFromStart;
    }

    public async Task EndAsync(RunEnd end)
    {
        var outcome = OutcomeOf(end);
        var recoveryId = recovery?.Done?.RecoveryId;
        var after = recoveryId is null ? "" : $" after Recovery {recoveryId}";
        log(outcome == Outcome.Completed ? TraceEventType.Information : TraceEventType.Error, $"[Reparo.run] The run ended: {TextOf(outcome)}{after} (case_id={CaseId})");
        if (reparo is null || recoveryId is null)
        {
            return;
        }

        var success = outcome == Outcome.Completed;
        try
        {
            await reparo.ReportAsync(recoveryId, success).ConfigureAwait(false);
            log(TraceEventType.Information, $"[Reparo.report] report_result sent for Recovery {recoveryId}: success {(success ? "true" : "false")} (case_id={CaseId})");
        }
        catch (Exception exception)
        {
            log(TraceEventType.Warning, $"[Reparo.report] report_result for Recovery {recoveryId} failed: {exception.GetType().Name} (case_id={CaseId})");
        }
    }

    private static string TextOf(Outcome outcome) => outcome switch
    {
        Outcome.Completed => "completed",
        Outcome.Local => "local",
        Outcome.RecoveryFailed => "recovery_failed",
        Outcome.RecoveryUnavailable => "recovery_unavailable",
        Outcome.PayloadRejected => "recovery_unavailable/payload_rejected",
        Outcome.RecoveryTimedOut => "recovery_unavailable/timeout",
        Outcome.ContinuationRejected => "continuation_rejected",
        Outcome.ContinuationFailed => "continuation_failed",
        Outcome.BusinessException => "business_exception",
    };

    private Outcome OutcomeOf(RunEnd end) => end switch
    {
        RunEnd.ReachedEnd => Outcome.Completed,
        RunEnd.BusinessException => Outcome.BusinessException,
        RunEnd.Failure when continued => Outcome.ContinuationFailed,
        RunEnd.Failure => recovery is null ? Outcome.Local : FailedAfter(recovery.Ending),
    };

    private static Outcome FailedAfter(RecoveryEnding ending) => ending switch
    {
        RecoveryEnding.KeyRejected => Outcome.Local,
        RecoveryEnding.Recovered => Outcome.ContinuationRejected,
        RecoveryEnding.Failed => Outcome.RecoveryFailed,
        RecoveryEnding.Unavailable => Outcome.RecoveryUnavailable,
        RecoveryEnding.PayloadRejected => Outcome.PayloadRejected,
        RecoveryEnding.TimedOut => Outcome.RecoveryTimedOut,
        RecoveryEnding.SessionLost => Outcome.Local,
    };

    private string? RefusalOf(Failure failure, BlockDefinition activity, string eventId) => failure.Kind switch
    {
        FailureKind.ProcessBug => "it is a Process bug",
        FailureKind.InfrastructureFailure => "it is an Infrastructure failure",
        FailureKind.UiFailure when notRecoverable.Contains(activity.Id) => $"Activity '{activity.Name}' is not recoverable",
        FailureKind.UiFailure when notRecoverable.Contains(eventId) => "the Event is not recoverable",
        FailureKind.UiFailure when handedOver => "the run already had its one Recovery",
        FailureKind.UiFailure => null,
    };

    private Action<TraceEventType, string> RecoveryLog(BlockDefinition activity, string eventId) =>
        (level, message) => log(level, $"[Reparo.recovery] {message} (case_id={CaseId}, activity_id={activity.Id}, event_id={eventId})");

    private async Task RecoverAsync(IRecoveryClient client, BlockDefinition activity, string eventId, UiError error, CancellationToken cancellation)
    {
        var failedEvent = activity.Blocks.First(block => block.Id == eventId);
        var recoveryLog = RecoveryLog(activity, eventId);

        recoveryLog(TraceEventType.Information, "UI failure handed to Reparo");
        Modalities? modalities = null;
        try
        {
            modalities = startModalities(recoveryLog);
            var payload = Payload.Of(process, activity, failedEvent, error, CaseId, modalities.Names);
            recovery = await client.RecoverAsync(payload, modalities, recoveryLog, cancellation).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception)
        {
            // However the client breaks, the author's handlers must still get the original exception.
            recoveryLog(TraceEventType.Warning, $"No Recovery: {exception.GetType().Name}");
            recovery = new(RecoveryEnding.Unavailable);
            return;
        }
        finally
        {
            // A key Reparo left down would stay down for the rest of the run, and for the user after it.
            modalities?.Release(recoveryLog);
        }

        if (recovery is { Ending: RecoveryEnding.Recovered, Done: { } done })
        {
            Follow(done, eventId, recoveryLog);
        }
        else if (recovery.Ending == RecoveryEnding.Failed)
        {
            recoveryLog(TraceEventType.Warning, "Reparo did not recover the UI");
        }
    }

    private void Follow(Done done, string failedEventId, Action<TraceEventType, string> recoveryLog)
    {
        if (RejectionOf(done, failedEventId) is { } rejection)
        {
            recoveryLog(TraceEventType.Warning, $"Reparo's Continuation can't be followed: {rejection}");
            return;
        }

        resumePoint = new(done.ProcessFinished ? null : done.EventId);
        continued = true;
        recoveryLog(TraceEventType.Information, done.ProcessFinished ? "Reparo finished the Process" : "Reparo recovered the UI: running the Event again");
    }

    private string? RejectionOf(Done done, string failedEventId) => done switch
    {
        { ProcessFinished: true } => null,
        { EventId: null } => "it names no Event",
        _ when !process.Blocks.Any(block => block.Shape == Shape.Event && block.Id == done.EventId) => "it names an Event this Process doesn't have",
        { LoopIteration.Count: > 0 } => "it gives loop passes for an Event in no loop",
        _ when done.EventId != failedEventId => "the Bridge can only run the failed Event again",
        _ => null,
    };

    private sealed record ResumePoint(string? EventId);
}
