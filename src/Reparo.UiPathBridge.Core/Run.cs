using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public sealed class Run
{
    private const string CaseId = "1";
    private readonly BlockDefinition process;
    private readonly IRecoveryClient? reparo;
    private readonly Action<TraceEventType, string> log;
    private ResumePoint? resumePoint;
    private bool handedOver;
    private string? recoveryId;

    public Run(BlockDefinition process, IRecoveryClient? reparo, Action<TraceEventType, string> log)
    {
        this.process = process;
        this.reparo = reparo;
        this.log = log;
    }

    public Func<CancellationToken, Task>? RecoveryOf(string eventId)
    {
        // The definition doesn't look inside every UiPath activity, such as a Switch.
        if (reparo is null || handedOver || process.ParentOf(eventId) is not { } activity)
        {
            return null;
        }

        handedOver = true;
        return cancellation => RecoverAsync(reparo, activity, eventId, cancellation);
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

    public async Task EndAsync(bool completed)
    {
        if (reparo is null || recoveryId is null)
        {
            return;
        }

        try
        {
            await reparo.ReportAsync(recoveryId, completed).ConfigureAwait(false);
            log(TraceEventType.Information, $"[Reparo.report] report_result sent for Recovery {recoveryId}: success {(completed ? "true" : "false")} (case_id={CaseId})");
        }
        catch (Exception exception)
        {
            log(TraceEventType.Warning, $"[Reparo.report] report_result for Recovery {recoveryId} failed: {exception.GetType().Name} (case_id={CaseId})");
        }
    }

    private async Task RecoverAsync(IRecoveryClient client, BlockDefinition activity, string eventId, CancellationToken cancellation)
    {
        var failedEvent = activity.Blocks.First(block => block.Id == eventId);
        var ids = $"case_id={CaseId}, activity_id={activity.Id}, event_id={eventId}";
        log(TraceEventType.Information, $"[Reparo.recovery] UI failure handed to Reparo ({ids})");
        try
        {
            var payload = Payload.Of(process, activity, failedEvent, CaseId);
            var done = await client.RecoverAsync(payload, cancellation).ConfigureAwait(false);
            recoveryId = done?.RecoveryId;
            resumePoint = ResumePointIn(done, eventId);
            log(resumePoint is null ? TraceEventType.Warning : TraceEventType.Information, $"[Reparo.recovery] {Describe(resumePoint)} ({ids})");
        }
        catch (Exception exception)
        {
            log(TraceEventType.Warning, $"[Reparo.recovery] No Recovery: {exception.GetType().Name} ({ids})");
        }
    }

    private static ResumePoint? ResumePointIn(Done? done, string failedEventId) => done switch
    {
        { Success: true, ProcessFinished: true } => new(EventId: null),
        { Success: true } when done.EventId == failedEventId => new(failedEventId),
        _ => null,
    };

    private static string Describe(ResumePoint? resumePoint) => resumePoint switch
    {
        null => "Reparo did not recover the UI",
        { EventId: null } => "Reparo finished the Process",
        _ => "Reparo recovered the UI: running the Event again",
    };

    private sealed record ResumePoint(string? EventId);
}
