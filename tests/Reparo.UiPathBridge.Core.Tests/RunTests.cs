using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

public class RunTests
{
    private const string Failed = "Main-ReparoEvent_2";
    private const string Where = "(case_id=1, activity_id=Main-ReparoActivity_1, event_id=Main-ReparoEvent_2)";

    private static readonly BlockDefinition Process = new("Main-ReparoProcess_1", "Approve a spending request", Shape.Sequence, new[]
    {
        new[]
        {
            new BlockDefinition("Main-ReparoActivity_1", "Approve the request", Shape.Sequence, new[]
            {
                new[] { EventOf("Main-ReparoEvent_1", "Write the reason"), EventOf(Failed, "Confirm the approval") },
            }),
        },
    });

    private readonly ScriptedReparo reparo = new();
    private readonly List<string> logged = new();

    [Fact]
    public async Task TheFailedEventRunsAgainWhenReparoNamesIt()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();

        await run.RecoveryOf(Failed)!(default);

        Assert.Equal(NextStep.RunFromStart, run.StepFor(Failed));
        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
    }

    public static TheoryData<RecoveryEnd> AnswersWithNowhereToGoOn => new()
    {
        NotRecovered,
        Recovered(null),
        Recovered("Main-ReparoEvent_1"),
        Recovered("Main-ReparoEvent_9"),
        Recovered(Failed, 0),
        new(RecoveryEnding.KeyRejected),
        new(RecoveryEnding.Unavailable),
        new(RecoveryEnding.PayloadRejected),
        new(RecoveryEnding.TimedOut),
    };

    [Theory]
    [MemberData(nameof(AnswersWithNowhereToGoOn))]
    public async Task AnyOtherAnswerGivesUp(RecoveryEnd answer)
    {
        reparo.Answer = answer;
        var run = NewRun();

        await run.RecoveryOf(Failed)!(default);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
    }

    public static TheoryData<RecoveryEnd?, RunEnd, string> Outcomes => new()
    {
        { null, RunEnd.ReachedEnd, "completed" },
        { null, RunEnd.Failure, "local" },
        { null, RunEnd.BusinessException, "business_exception" },
        { Recovered(Failed), RunEnd.ReachedEnd, "completed" },
        { Recovered(Failed), RunEnd.Failure, "continuation_failed" },
        { Recovered(Failed), RunEnd.BusinessException, "business_exception" },
        { Finished, RunEnd.Failure, "continuation_failed" },
        { NotRecovered, RunEnd.Failure, "recovery_failed" },
        { NotRecovered, RunEnd.ReachedEnd, "completed" },
        { Recovered("Main-ReparoEvent_9"), RunEnd.Failure, "continuation_rejected" },
        { new(RecoveryEnding.KeyRejected), RunEnd.Failure, "local" },
        { new(RecoveryEnding.Unavailable), RunEnd.Failure, "recovery_unavailable" },
        { new(RecoveryEnding.PayloadRejected), RunEnd.Failure, "recovery_unavailable/payload_rejected" },
        { new(RecoveryEnding.TimedOut), RunEnd.Failure, "recovery_unavailable/timeout" },
    };

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task EachRunWritesOneOutcomeLine(RecoveryEnd? answer, RunEnd end, string outcome)
    {
        var run = NewRun();
        if (answer is not null)
        {
            reparo.Answer = answer;
            await run.RecoveryOf(Failed)!(default);
        }

        await run.EndAsync(end);

        var level = outcome == "completed" ? "Information" : "Error";
        var after = answer?.Done is null ? "" : " after Recovery recovery-1";
        Assert.Equal($"{level} [Reparo.run] The run ended: {outcome}{after} (case_id=1)", Assert.Single(logged, line => line.Contains("[Reparo.run]", StringComparison.Ordinal)));
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task OnlyACompletedRunReportsSuccessAndOnlyAfterADone(RecoveryEnd? answer, RunEnd end, string outcome)
    {
        var run = NewRun();
        if (answer is not null)
        {
            reparo.Answer = answer;
            await run.RecoveryOf(Failed)!(default);
        }

        await run.EndAsync(end);

        var expected = answer?.Done is null ? Array.Empty<(string, bool)>() : new[] { ("recovery-1", outcome == "completed") };
        Assert.Equal(expected, reparo.Reports);
    }

    [Fact]
    public async Task AClientThatThrowsLeavesReparoUnavailable()
    {
        reparo.RecoveryThrows = new InvalidOperationException();
        var run = NewRun();

        await run.RecoveryOf(Failed)!(default);
        await run.EndAsync(RunEnd.Failure);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
        Assert.Contains("Error [Reparo.run] The run ended: recovery_unavailable (case_id=1)", logged);
    }

    [Fact]
    public void AnEventMissingFromTheDefinitionIsNotHandedOver()
    {
        Assert.Null(NewRun().RecoveryOf("Main-ReparoEvent_9"));
    }

    [Fact]
    public async Task ASecondFailureIsNeverHandedOver()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        await run.RecoveryOf(Failed)!(default);

        Assert.Null(run.RecoveryOf(Failed));
    }

    public static TheoryData<Exception> ReportFailures => new() { new HttpRequestException(), new TaskCanceledException() };

    [Theory]
    [MemberData(nameof(ReportFailures))]
    public async Task AReportThatFailsOrTimesOutIsLoggedAndNeverSentAgain(Exception failure)
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        await run.RecoveryOf(Failed)!(default);
        reparo.ReportThrows = failure;

        await run.EndAsync(RunEnd.ReachedEnd);

        Assert.Single(reparo.Reports);
        Assert.Equal(
            new[]
            {
                "Information [Reparo.run] The run ended: completed after Recovery recovery-1 (case_id=1)",
                $"Warning [Reparo.report] report_result for Recovery recovery-1 failed: {failure.GetType().Name} (case_id=1)",
            },
            logged.Skip(2));
    }

    [Fact]
    public async Task ReparoGetsWhatFailedAndTheModelOfTheProcess()
    {
        await NewRun().RecoveryOf(Failed)!(default);

        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        Assert.Equal(2, payload.GetProperty("contract_version").GetInt32());
        Assert.Equal("Approve a spending request", payload.GetProperty("task_name").GetString());
        Assert.Equal("Approve the request", payload.GetProperty("recovery_task").GetString());
        var failed = payload.GetProperty("errored_act");
        Assert.Equal("Main-ReparoActivity_1", failed.GetProperty("activity_id").GetString());
        Assert.Equal("Confirm the approval", failed.GetProperty("event_name").GetString());
        Assert.Equal(Failed, failed.GetProperty("model_event_id").GetString());
        Assert.Equal(
            new[]
            {
                "process-start -> Main-ReparoEvent_1",
                "Main-ReparoEvent_1 -> Main-ReparoEvent_2",
                "Main-ReparoEvent_2 -> process-end",
            },
            XDocument.Parse(payload.GetProperty("model").GetString()!).Descendants()
                .Where(element => element.Name.LocalName == "sequenceFlow")
                .Select(flow => $"{flow.Attribute("sourceRef")!.Value} -> {flow.Attribute("targetRef")!.Value}"));
    }

    [Fact]
    public async Task EachLogLineSaysWhichPartOfTheBridgeWroteItAndWhere()
    {
        reparo.Answer = Recovered(Failed);
        reparo.Says = (TraceEventType.Warning, "Reparo sent a message the Bridge doesn't know (news); skipped");
        var run = NewRun();

        await run.RecoveryOf(Failed)!(default);
        await run.EndAsync(RunEnd.ReachedEnd);

        Assert.Equal(
            new[]
            {
                $"Information [Reparo.recovery] UI failure handed to Reparo {Where}",
                $"Warning [Reparo.recovery] Reparo sent a message the Bridge doesn't know (news); skipped {Where}",
                $"Information [Reparo.recovery] Reparo recovered the UI: running the Event again {Where}",
                "Information [Reparo.run] The run ended: completed after Recovery recovery-1 (case_id=1)",
                "Information [Reparo.report] report_result sent for Recovery recovery-1: success true (case_id=1)",
            },
            logged);
    }

    private static RecoveryEnd NotRecovered => new(RecoveryEnding.Failed, new Done("recovery-1", ProcessFinished: false, EventId: null, Array.Empty<int>()));

    private static RecoveryEnd Finished => new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: true, EventId: null, Array.Empty<int>()));

    private static RecoveryEnd Recovered(string? eventId, params int[] passes) =>
        new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, eventId, passes));

    private Run NewRun() => new(Process, reparo, (level, message) => logged.Add($"{level} {message}"));

    private static BlockDefinition EventOf(string id, string name) =>
        new(id, name, Shape.Event, Array.Empty<IReadOnlyList<BlockDefinition>>());

    private sealed class ScriptedReparo : IRecoveryClient
    {
        public RecoveryEnd Answer { get; set; } = new(RecoveryEnding.Unavailable);

        public (TraceEventType Level, string Message)? Says { get; set; }

        public Exception? RecoveryThrows { get; set; }

        public Exception? ReportThrows { get; set; }

        public List<string> Payloads { get; } = new();

        public List<(string RecoveryId, bool Success)> Reports { get; } = new();

        public Task<RecoveryEnd> RecoverAsync(string payload, Action<TraceEventType, string> log, CancellationToken cancellation)
        {
            Payloads.Add(payload);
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
}
