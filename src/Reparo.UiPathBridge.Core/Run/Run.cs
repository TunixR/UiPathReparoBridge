using System.Diagnostics;
using System.Globalization;

namespace Reparo.UiPathBridge.Core;

public sealed class Run
{
    private static readonly TimeSpan StopPoll = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan KillReportLimit = TimeSpan.FromSeconds(2);

    private readonly BlockDefinition process;
    private readonly ModelExport modelExport;
    private readonly IRecoveryClient? reparo;
    private readonly StartModalities startModalities;
    private readonly Action<TraceEventType, string> log;
    private readonly JobStopping jobStopping;
    private readonly HashSet<string> notRecoverable = new();
    private readonly HashSet<string> secretTasks = new();
    private readonly Dictionary<string, string> recoveryTasks = new();
    private readonly Dictionary<string, (BlockDefinition Activity, BlockDefinition Task)> tasks;
    private readonly List<TaskEvent> uiLog = new();
    private readonly Dictionary<string, int> runningPasses = new();
    private readonly Dictionary<(string Loop, string OuterPasses), int> highestPasses = new();
    private TaskEvent? runningEvent;
    private VariablesSnapshot variablesAtEventStart = new(Array.Empty<VariableState>());
    private bool handedOver;
    private RecoveryEnd? recovery;
    private ResumePoint? resumePoint;
    private bool continued;

    public Run(BlockDefinition process, string caseId, ModelExport modelExport, IRecoveryClient? reparo, StartModalities startModalities, Action<TraceEventType, string> log, JobStopping? jobStopping = null)
    {
        this.process = process;
        CaseId = caseId;
        this.modelExport = modelExport;
        this.reparo = reparo;
        this.startModalities = startModalities;
        this.log = log;
        this.jobStopping = jobStopping ?? (() => false);
        tasks = process.Tasks.ToDictionary(block => block.Id, block => (ActivityOf(block), block));
    }

    public string CaseId { get; }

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

    /// <summary>Says in the log that an Activity starts, in the loop passes running now.</summary>
    public void EnterActivity(string activityId)
    {
        if (process.Blocks.FirstOrDefault(block => block.Id == activityId) is { } activity)
        {
            log(TraceEventType.Information, $"[Reparo.run] Activity '{activity.Name}' entered (case_id={CaseId}, activity_id={activityId}, loop_iteration=[{PassesField(activityId)}])");
        }
    }

    /// <summary>
    /// Starts an Event of a Task, to be told what the Task's UiPath UI activities do. Returns null for a Task the Process
    /// definition doesn't list.
    /// </summary>
    public TaskEvent? EnterTask(string taskId, params VariableState[] variables)
    {
        runningEvent = tasks.TryGetValue(taskId, out var entered) ? new(entered.Activity, entered.Task, InPasses(entered.Task), secretTasks) : null;
        variablesAtEventStart = new(reparo is null || handedOver ? Array.Empty<VariableState>() : variables);
        if (runningEvent is not null)
        {
            EventLog(runningEvent)(UiPathLevel.Trace, $"Event of Task '{runningEvent.Task.Name}' started");
        }

        return runningEvent;
    }

    /// <summary>Adds the Event of the Task that ran to its end to the UI log. Throws when more than one UI action counts for it.</summary>
    public void CloseTask(string taskId, DateTimeOffset at)
    {
        // The definition doesn't look inside every UiPath activity, such as a Switch. And a Continuation that goes on
        // elsewhere completes the failed Task without running it to its end.
        if (resumePoint is not null || runningEvent is null || runningEvent.Task.Id != taskId)
        {
            return;
        }

        if (runningEvent.TwoActions is { } actions)
        {
            throw new ProcessBugException($"Task '{runningEvent.Task.Name}' did two UI actions, '{actions.First}' and then '{actions.Second}'. A Task holds one UI action: give each its own Reparo Task.");
        }

        // The UI log keeps the Event itself. Once it closes, only a Task found to be Secret changes what it says: the
        // UiTracker lets go of it as its Task ends, and StartOver reaches only the Event of a Task that hasn't closed.
        runningEvent.Close(at);
        uiLog.Add(runningEvent);
        EventLog(runningEvent)(UiPathLevel.Trace, $"Event of Task '{runningEvent.Task.Name}' ended: {ActionText(runningEvent.Logged)}");
    }

    /// <summary>Says in the log that the UI log misses a UiPath activity, which broke as it was read.</summary>
    public void MissedUiPathActivity(Exception exception) =>
        log(TraceEventType.Warning, $"[Reparo.run] The UI log misses a UiPath activity that couldn't be read: {exception.GetType().Name} (case_id={CaseId})");

    public Func<CancellationToken, Task>? RecoveryOf(string taskId, Failure failure, string? application)
    {
        if (reparo is null || runningEvent is not { } failed || failed.Task.Id != taskId)
        {
            return null;
        }

        var activity = failed.Activity;
        if (ContradictionOf(failed, failure) is { } contradiction)
        {
            RecoveryLog(activity, taskId)(TraceEventType.Warning, $"The file Subprocess '{failed.Task.Name}' invokes {contradiction}");
        }

        if (RefusalOf(failure, failed) is { } refusal)
        {
            RecoveryLog(activity, taskId)(TraceEventType.Information, $"Not handed to Reparo: {refusal}");
            return null;
        }

        // Only a UI failure gets past the refusals, and every UI failure has its error.
        var errored = new ErroredActivity(failed, recoveryTasks.GetValueOrDefault(activity.Id, activity.Name), application, failure.Error!);
        handedOver = true;
        return cancellation => RecoverAsync(reparo, errored, cancellation);
    }

    // An Activity or Task says so each time it starts, since its expression may give another answer in another pass.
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

    public void SetRecoveryTask(string activityId, string? task)
    {
        if (string.IsNullOrWhiteSpace(task))
        {
            recoveryTasks.Remove(activityId);
        }
        else
        {
            recoveryTasks[activityId] = task;
        }
    }

    /// <summary>
    /// Starts pass <paramref name="pass"/> of a loop. A Continuation may take a While's pass that its condition, checked
    /// again on the way, doesn't pick: <paramref name="conditionPicksIt"/> is then false, and the log has a Warning.
    /// </summary>
    public void EnterPass(string loopId, int pass, bool conditionPicksIt = true)
    {
        if (!conditionPicksIt)
        {
            var loop = process.Blocks.Single(block => block.Id == loopId);
            log(TraceEventType.Warning, $"[Reparo.run] Reparo's Continuation takes pass {pass} of '{loop.Name}', which its condition doesn't pick (case_id={CaseId})");
        }

        runningPasses[loopId] = pass;
        var started = (loopId, PassesField(loopId));
        highestPasses[started] = Math.Max(pass, highestPasses.GetValueOrDefault(started, pass));
    }

    public void LeaveLoop(string loopId) => runningPasses.Remove(loopId);

    /// <summary>
    /// Sets where the run goes on after Reparo Break or Reparo Continue <paramref name="blockId"/>: out of the innermost
    /// loop around it, or into that loop's next pass.
    /// </summary>
    public void Jump(string blockId)
    {
        var jump = process.Blocks.FirstOrDefault(block => block.Id == blockId);
        if (jump is null || process.PathTo(blockId)!.Loops().LastOrDefault() is not { } loop)
        {
            throw new ProcessBugException($"Reparo Break or Reparo Continue '{jump?.Name ?? blockId}' sits outside every Reparo For Each and Reparo While, or inside a Reparo Task.");
        }

        resumePoint = new(jump.Shape == Shape.Break ? ResumeKind.OutOfLoop : ResumeKind.NextPass, loop.Id, Array.Empty<int>(), Array.Empty<Enclosing>());
    }

    /// <summary>
    /// What block <paramref name="blockId"/> does next. On the way to where a Continuation, Break or Continue goes on, a
    /// block completes unless it holds the target Task in the passes running now, or is the loop a Break leaves or a
    /// Continue goes on in. A block that holds the target Task enters the arm and pass that lead there, which wins over
    /// <paramref name="armPicked"/>, the arm its condition picks.
    /// </summary>
    public NextStep StepFor(string blockId, int? armPicked = null) => resumePoint is null ? NextStep.RunNextChild : resumePoint.Kind switch
    {
        ResumeKind.AtTask => StepTowards(blockId, armPicked),
        ResumeKind.ProcessEnd => NextStep.SkipRest,
        ResumeKind.OutOfLoop => StepOutOf(resumePoint.BlockId, blockId, NextStep.SkipRest),
        ResumeKind.NextPass => StepOutOf(resumePoint.BlockId, blockId, NextStep.NextPass),
    };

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
        // The UiPath Robot ends the Executor a few seconds after a Kill, whether or not the run finished.
        using var killWindow = new CancellationTokenSource(end == RunEnd.Killed ? KillReportLimit : Timeout.InfiniteTimeSpan);
        try
        {
            await reparo.ReportAsync(recoveryId, success, killWindow.Token).ConfigureAwait(false);
            log(TraceEventType.Information, $"[Reparo.report] report_result sent for Recovery {recoveryId}: success {(success ? "true" : "false")} (case_id={CaseId})");
        }
        catch (Exception exception)
        {
            log(TraceEventType.Warning, $"[Reparo.report] report_result for Recovery {recoveryId} failed: {exception.GetType().Name} (case_id={CaseId})");
        }
    }

    private NextStep StepOutOf(string loopId, string blockId, NextStep atTheLoop)
    {
        if (blockId != loopId)
        {
            return NextStep.SkipRest;
        }

        resumePoint = null;
        return atTheLoop;
    }

    private NextStep StepTowards(string blockId, int? armPicked)
    {
        var (_, target, passes, path) = resumePoint!;
        if (blockId == target)
        {
            if (!RunningIn(path.Count))
            {
                return NextStep.SkipRest;
            }

            resumePoint = null;
            runningEvent?.StartOver();
            return NextStep.RunFromStart;
        }

        var at = path.ToList().FindIndex(enclosing => enclosing.Block.Id == blockId);
        if (at < 0 || !RunningIn(at))
        {
            return NextStep.SkipRest;
        }

        var (block, arm) = path[at];
        if (block.Shape.IsChoice() && armPicked is { } picked && picked != arm)
        {
            var picker = block.Shape == Shape.Switch ? "expression" : "condition";
            log(TraceEventType.Warning, $"[Reparo.run] Reparo's Continuation takes the {block.Arms[arm].Label} arm of '{block.Name}', which its {picker} doesn't pick (case_id={CaseId})");
        }

        var pass = block.Shape.IsLoop() ? passes[path.Take(at).Loops().Count()] : 0;
        return new(StepKind.Enter, arm, pass, target);

        // A block holds the target only in the passes the target names for the loops around the block.
        bool RunningIn(int blocksAround) =>
            path.Take(blocksAround).Loops().Select((loop, index) => runningPasses.TryGetValue(loop.Id, out var running) && running == passes[index]).All(same => same);
    }

    // The Reparo Activity is the nearest Sequence: control flow may sit between it and the Task, never a Process.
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
        Outcome.Stopped => "stopped",
        Outcome.Killed => "killed",
    };

    private Outcome OutcomeOf(RunEnd end) => end switch
    {
        RunEnd.ReachedEnd => Outcome.Completed,
        RunEnd.BusinessException => Outcome.BusinessException,
        RunEnd.Killed => Outcome.Killed,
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
        RecoveryEnding.Stopped => Outcome.Stopped,
        RecoveryEnding.Killed => Outcome.Killed,
    };

    private string? RefusalOf(Failure failure, TaskEvent failed) => failure.Kind switch
    {
        FailureKind.ProcessBug => "it is a Process bug",
        FailureKind.InfrastructureFailure => "it is an Infrastructure failure",
        FailureKind.UiFailure when failure.EscapedFrom is not null => "the run of a file it invoked already had it",
        FailureKind.UiFailure when failed.Task.Invocation is { Instrumented: true } => "the file it invokes recovers its own failures",
        FailureKind.UiFailure when failure.CrossedIsolated => "an Isolated invoke hides whether the run of a file it invoked already had it",
        FailureKind.UiFailure when notRecoverable.Contains(failed.Activity.Id) => $"Activity '{failed.Activity.Name}' is not recoverable",
        FailureKind.UiFailure when notRecoverable.Contains(failed.Task.Id) => "the Task is not recoverable",
        FailureKind.UiFailure when handedOver => "the run already had its one Recovery",
        FailureKind.UiFailure when jobStopping() => "the job is stopping",
        FailureKind.UiFailure => null,
    };

    private static string? ContradictionOf(TaskEvent failed, Failure failure)
    {
        if (failed.Task.Invocation is not { } invocation)
        {
            return null;
        }

        if (failure.EscapedFrom is { } escaped && failed.InvokedFile is { } invoked && WithoutExtension(escaped) == WithoutExtension(invoked))
        {
            return invocation.Instrumented ? null : "has a Reparo Process, but the Subprocess isn't Instrumented";
        }

        // Any other kind of failure may be the invoke's own, such as a file that isn't there.
        var escapedNoRunOfTheFile = failure.Kind == FailureKind.UiFailure && (failure.EscapedFrom is not null || !failure.CrossedIsolated);
        return invocation.Instrumented && escapedNoRunOfTheFile ? "has no Reparo Process around what failed, but the Subprocess is Instrumented" : null;
    }

    // UiPath gives a run its file as the invoke wrote it, and the invoke takes one with or without its extension.
    private static string WithoutExtension(string file) => Path.ChangeExtension(file.Trim(), null).ToUpperInvariant();

    private Action<TraceEventType, string> RecoveryLog(BlockDefinition activity, string taskId) => TaskLog("recovery", activity, taskId);

    private Action<TraceEventType, string> EventLog(TaskEvent taskEvent) => TaskLog("run", taskEvent.Activity, taskEvent.Task.Id);

    private Action<TraceEventType, string> TaskLog(string tag, BlockDefinition activity, string taskId)
    {
        var passes = PassesField(taskId);
        return (level, message) => log(level, $"[Reparo.{tag}] {message} (case_id={CaseId}, activity_id={activity.Id}, task_id={taskId}, loop_iteration=[{passes}])");
    }

    // What an Event typed is never logged, only how long it is.
    private static string ActionText(LoggedUiPathActivity? logged) => logged switch
    {
        null => "no UI action",
        { Input: null } => ActionOnTarget(logged),
        { Input.Text: UiPathActivities.Masked } => $"{ActionOnTarget(logged)}, input masked",
        _ => $"{ActionOnTarget(logged)}, input of {logged.Input.Text.Length} characters",
    };

    private static string ActionOnTarget(LoggedUiPathActivity logged) => logged.Target is null ? logged.ActionType : $"{logged.ActionType} on {logged.Target}";

    private async Task RecoverAsync(IRecoveryClient client, ErroredActivity errored, CancellationToken cancellation)
    {
        var recoveryLog = RecoveryLog(errored.Event.Activity, errored.Event.Task.Id);

        recoveryLog(TraceEventType.Information, "UI failure handed to Reparo");
        Modalities? modalities = null;
        try
        {
            modalities = startModalities(recoveryLog);
            var variables = variablesAtEventStart.Sent;
            var payload = Payload.Of(process, modelExport.Of(process.WithSecretTasks(secretTasks), variables.Keys, recoveryLog), variables, uiLog, errored, CaseId, modalities.Actions);
            using var stopped = new CancellationTokenSource();
            using var recovering = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            var watching = WatchForStopAsync(stopped, recovering.Token);
            try
            {
                recovery = await client.RecoverAsync(payload, modalities, recoveryLog, stopped.Token, cancellation).ConfigureAwait(false);
            }
            finally
            {
                recovering.Cancel();
                await watching.ConfigureAwait(false);
            }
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

    private async Task WatchForStopAsync(CancellationTokenSource stopped, CancellationToken recovering)
    {
        try
        {
            while (!jobStopping())
            {
                await Task.Delay(StopPoll, recovering).ConfigureAwait(false);
            }

            stopped.Cancel();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Follow(Done done, Action<TraceEventType, string> recoveryLog)
    {
        var (target, variables, rejection) = Continuation.Of(process, done, variablesAtEventStart);
        rejection ??= target is null ? null : WhilePassRejection(target);
        if (rejection is not null)
        {
            recoveryLog(TraceEventType.Warning, $"Reparo's Continuation can't be followed: {rejection}");
            return;
        }

        ResumeVariables = variables;
        resumePoint = target is null
            ? new(ResumeKind.ProcessEnd, process.Id, Array.Empty<int>(), Array.Empty<Enclosing>())
            : new(ResumeKind.AtTask, target.TaskId, target.Passes, process.PathTo(target.TaskId)!);
        continued = true;
        recoveryLog(TraceEventType.Information, target is null ? "Reparo finished the Process" : $"Reparo recovered the UI: the run goes on at Task '{tasks[target.TaskId].Task.Name}{PassesText(target.Passes)}'");
    }

    // A While has no list to check a pass against, only the passes this run started.
    private string? WhilePassRejection(TaskPass target)
    {
        var loops = process.PathTo(target.TaskId)!.Loops().ToList();
        for (var at = 0; at < loops.Count; at++)
        {
            var (loop, pass) = (loops[at], target.Passes[at]);
            if (loop.Shape is not (Shape.While or Shape.DoWhile))
            {
                continue;
            }

            var entered = highestPasses.TryGetValue((loop.Id, PassesKey(target.Passes.Take(at))), out var highest);
            if (!entered && pass > 0)
            {
                return $"it names pass {pass} of loop '{loop.Name}', which the run never entered";
            }

            if (entered && pass > highest + 1)
            {
                return $"it names pass {pass} of loop '{loop.Name}', but the run reached only pass {highest} of it";
            }
        }

        return null;
    }

    private static string PassesKey(IEnumerable<int> passes) => string.Join(',', passes.Select(pass => pass.ToString(CultureInfo.InvariantCulture)));

    private string PassesField(string blockId) => PassesKey(RunningPassesAround(blockId));

    private string InPasses(BlockDefinition block) => block.Name + PassesText(RunningPassesAround(block.Id));

    private IEnumerable<int> RunningPassesAround(string blockId) =>
        process.PathTo(blockId)!.Loops().Select(loop => runningPasses.GetValueOrDefault(loop.Id));

    private static string PassesText(IEnumerable<int> passes) =>
        string.Concat(passes.Select(pass => $"#{pass.ToString(CultureInfo.InvariantCulture)}")) is { Length: > 0 } text ? $" {text}" : "";

    private enum ResumeKind
    {
        AtTask,
        ProcessEnd,
        OutOfLoop,
        NextPass,
    }

    private sealed record ResumePoint(ResumeKind Kind, string BlockId, IReadOnlyList<int> Passes, IReadOnlyList<Enclosing> Path);
}
