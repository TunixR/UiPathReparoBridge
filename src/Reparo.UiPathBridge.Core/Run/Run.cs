using System.Diagnostics;
using System.Globalization;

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
    private readonly Dictionary<string, int> runningPasses = new();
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
        events = process.Events.ToDictionary(block => block.Id, block => (ActivityOf(block), block));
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

        uiLog.Add(new(closed.Activity, closed.Event, InPasses(closed.Event), performance.Logged, at));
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
        var errored = new ErroredActivity(activity, failed.Event, InPasses(failed.Event), performance.Attempt, application, failure.Error!);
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

    public void EnterPass(string loopId, int pass) => runningPasses[loopId] = pass;

    public void LeaveLoop(string loopId) => runningPasses.Remove(loopId);

    /// <summary>
    /// What block <paramref name="blockId"/> does next. On the way to where a Continuation goes on, a block completes
    /// unless it holds the target Event in the passes running now. A block that holds it enters the arm and pass that
    /// lead there, which wins over <paramref name="armPicked"/>, the arm its condition picks.
    /// </summary>
    public NextStep StepFor(string blockId, int? armPicked = null)
    {
        if (resumePoint is null)
        {
            return NextStep.RunNextChild;
        }

        if (resumePoint.Target is not { } target)
        {
            return NextStep.SkipRest;
        }

        var path = resumePoint.Path;
        if (blockId == target.EventId)
        {
            if (!RunningIn(path.Count))
            {
                return NextStep.SkipRest;
            }

            resumePoint = null;
            performance.StartOver();
            return NextStep.RunFromStart;
        }

        var at = path.ToList().FindIndex(enclosing => enclosing.Block.Id == blockId);
        if (at < 0 || !RunningIn(at))
        {
            return NextStep.SkipRest;
        }

        var (block, arm) = path[at];
        if (block.Shape == Shape.Choice && armPicked is { } picked && picked != arm)
        {
            log(TraceEventType.Warning, $"[Reparo.run] Reparo's Continuation takes the {block.Arms[arm].Label} arm of '{block.Name}', which its condition doesn't pick (case_id={CaseId})");
        }

        var pass = block.Shape == Shape.Loop ? target.Passes[path.Take(at).Loops().Count()] : 0;
        return new(StepKind.Enter, arm, pass, target.EventId);

        // A block holds the target only in the passes the target names for the loops around the block.
        bool RunningIn(int blocksAround) =>
            path.Take(blocksAround).Loops().Select((loop, index) => runningPasses.TryGetValue(loop.Id, out var running) && running == target.Passes[index]).All(same => same);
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

    // The Reparo Activity is the nearest Sequence: control flow may sit between it and the Event, never a Process.
    private BlockDefinition ActivityOf(BlockDefinition block) =>
        process.PathTo(block.Id)!.Last(enclosing => enclosing.Block.Shape == Shape.Sequence).Block;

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

    private Action<TraceEventType, string> RecoveryLog(BlockDefinition activity, string eventId)
    {
        var passes = string.Join(',', RunningPassesAround(eventId).Select(pass => pass.ToString(CultureInfo.InvariantCulture)));
        return (level, message) => log(level, $"[Reparo.recovery] {message} (case_id={CaseId}, activity_id={activity.Id}, event_id={eventId}, loop_iteration=[{passes}])");
    }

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
            Follow(done, recoveryLog);
        }
        else if (recovery.Ending == RecoveryEnding.Failed)
        {
            recoveryLog(TraceEventType.Warning, "Reparo did not recover the UI");
        }
    }

    private void Follow(Done done, Action<TraceEventType, string> recoveryLog)
    {
        var (target, variables, rejection) = Continuation.Of(process, done, variablesAtEventStart);
        if (rejection is not null)
        {
            recoveryLog(TraceEventType.Warning, $"Reparo's Continuation can't be followed: {rejection}");
            return;
        }

        ResumeVariables = variables;
        resumePoint = new(target, target is null ? Array.Empty<Enclosing>() : process.PathTo(target.EventId)!);
        continued = true;
        recoveryLog(TraceEventType.Information, target is null ? "Reparo finished the Process" : $"Reparo recovered the UI: the run goes on at Event '{events[target.EventId].Event.Name}{PassesText(target.Passes)}'");
    }

    private string InPasses(BlockDefinition block) => block.Name + PassesText(RunningPassesAround(block.Id));

    private IEnumerable<int> RunningPassesAround(string blockId) =>
        process.PathTo(blockId)!.Loops().Select(loop => runningPasses.GetValueOrDefault(loop.Id));

    private static string PassesText(IEnumerable<int> passes) =>
        string.Concat(passes.Select(pass => $"#{pass.ToString(CultureInfo.InvariantCulture)}")) is { Length: > 0 } text ? $" {text}" : "";

    private sealed record ResumePoint(EventPass? Target, IReadOnlyList<Enclosing> Path);
}
