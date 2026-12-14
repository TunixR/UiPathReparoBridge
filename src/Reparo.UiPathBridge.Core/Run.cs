using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public sealed class Run
{
    private const string CaseId = "1";
    private readonly BlockDefinition process;
    private readonly ModelExport modelExport;
    private readonly IRecoveryClient? reparo;
    private readonly StartModalities startModalities;
    private readonly Action<TraceEventType, string> log;
    private readonly HashSet<string> notRecoverable = new();
    private readonly Dictionary<string, (BlockDefinition Activity, BlockDefinition Event)> events;
    private readonly List<LoggedEvent> uiLog = new();
    private EventPerformance performance = new();
    private VariablesSnapshot variablesAtEventStart = new(Array.Empty<VariableState>());
    private bool handedOver;
    private RecoveryEnd? recovery;
    private ResumePoint? resumePoint;
    private bool continued;

    public Run(BlockDefinition process, ModelExport modelExport, IRecoveryClient? reparo, StartModalities startModalities, Action<TraceEventType, string> log)
    {
        this.process = process;
        this.modelExport = modelExport;
        this.reparo = reparo;
        this.startModalities = startModalities;
        this.log = log;
        events = process.Blocks.Prepend(process)
            .SelectMany(parent => parent.Arms.SelectMany(arm => arm).Where(child => child.Shape == Shape.Event).Select(child => (Activity: parent, Event: child)))
            .ToDictionary(found => found.Event.Id);
    }

    public IReadOnlyDictionary<string, object?> ResumeVariables { get; private set; } = new Dictionary<string, object?>();

    /// <summary>Warns of the Variables that Reparo can neither see nor change.</summary>
    public void Start(params VariableState[] variables)
    {
        if (reparo is null)
        {
            return;
        }

        var keptLive = new VariablesSnapshot(variables).KeptLive.Select(variable => $"{variable.Name} ({variable.Type})").ToList();
        if (keptLive.Count > 0)
        {
            log(TraceEventType.Warning, $"[Reparo.run] Reparo can't see or change these Variables: {string.Join(", ", keptLive)} (case_id={CaseId})");
        }
    }

    /// <summary>Starts a performance of an Event, to be told what the Event's UiPath UI activities do.</summary>
    public EventPerformance EnterEvent(params VariableState[] variables)
    {
        performance = new();
        variablesAtEventStart = new(reparo is null || handedOver ? Array.Empty<VariableState>() : variables);
        return performance;
    }

    /// <summary>Adds the Event that ran to its end to the UI log. Throws when more than one of its UI actions succeeded.</summary>
    public void CloseEvent(string eventId, DateTimeOffset at)
    {
        // The definition doesn't look inside every UiPath activity, such as a Switch. And a Continuation that goes on
        // elsewhere completes the failed Event without running it to its end.
        if (resumePoint is not null || !events.TryGetValue(eventId, out var closed))
        {
            return;
        }

        if (performance.TwoActions is { } actions)
        {
            throw new ProcessBugException($"Event '{closed.Event.Name}' did two UI actions, '{actions.First}' and then '{actions.Second}'. An Event holds one UI action: give each its own Reparo Event.");
        }

        uiLog.Add(new(closed.Activity, closed.Event, performance.Logged, at));
    }

    /// <summary>Says in the log that the UI log misses a UiPath activity, which broke as it was read.</summary>
    public void MissedUiPathActivity(Exception exception) =>
        log(TraceEventType.Warning, $"[Reparo.run] The UI log misses a UiPath activity that couldn't be read: {exception.GetType().Name} (case_id={CaseId})");

    public Func<CancellationToken, Task>? RecoveryOf(string eventId, Failure failure, string? application)
    {
        if (reparo is null || !events.TryGetValue(eventId, out var failed))
        {
            return null;
        }

        var activity = failed.Activity;
        if (RefusalOf(failure, activity, eventId) is { } refusal)
        {
            RecoveryLog(activity, eventId)(TraceEventType.Information, $"Not handed to Reparo: {refusal}");
            return null;
        }

        // Only a UI failure gets past the refusals, and every UI failure has its error.
        var errored = new ErroredActivity(activity, failed.Event, performance.Attempt, application, failure.Error!);
        handedOver = true;
        return cancellation => RecoverAsync(reparo, errored, cancellation);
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
        performance.StartOver();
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

    private async Task RecoverAsync(IRecoveryClient client, ErroredActivity errored, CancellationToken cancellation)
    {
        var eventId = errored.Event.Id;
        var recoveryLog = RecoveryLog(errored.Activity, eventId);

        recoveryLog(TraceEventType.Information, "UI failure handed to Reparo");
        Modalities? modalities = null;
        try
        {
            modalities = startModalities(recoveryLog);
            var payload = Payload.Of(process, modelExport.Of(process, recoveryLog), variablesAtEventStart.Sent, uiLog, errored, CaseId, modalities.Names);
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
        var rejection = RejectionOf(done, failedEventId);
        if (rejection is null && !done.ProcessFinished)
        {
            (var resumed, rejection) = variablesAtEventStart.ResumeWith(done.Variables);
            ResumeVariables = resumed ?? ResumeVariables;
        }

        if (rejection is not null)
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
        _ when !events.ContainsKey(done.EventId) => "it names an Event this Process doesn't have",
        { LoopIteration.Count: > 0 } => "it gives loop passes for an Event in no loop",
        _ when done.EventId != failedEventId => "the Bridge can only run the failed Event again",
        _ => null,
    };

    private sealed record ResumePoint(string? EventId);
}
