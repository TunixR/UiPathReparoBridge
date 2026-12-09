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

    private static readonly Failure Missing = new(FailureKind.UiFailure, ErrorCode.UiElementTimeout);

    private readonly ScriptedReparo reparo = new();
    private readonly FakeModality vision = new();
    private readonly List<string> logged = new();

    [Fact]
    public async Task TheFailedEventRunsAgainWhenReparoNamesIt()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();

        await run.RecoveryOf(Failed, Missing)!(default);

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
        new(RecoveryEnding.SessionLost),
    };

    [Theory]
    [MemberData(nameof(AnswersWithNowhereToGoOn))]
    public async Task AnyOtherAnswerGivesUp(RecoveryEnd answer)
    {
        reparo.Answer = answer;
        var run = NewRun();

        await run.RecoveryOf(Failed, Missing)!(default);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
    }

    public static TheoryData<RecoveryEnd?, RunEnd, string, bool?> Outcomes => new()
    {
        { null, RunEnd.ReachedEnd, "Information [Reparo.run] The run ended: completed (case_id=1)", null },
        { null, RunEnd.Failure, "Error [Reparo.run] The run ended: local (case_id=1)", null },
        { null, RunEnd.BusinessException, "Error [Reparo.run] The run ended: business_exception (case_id=1)", null },
        { Recovered(Failed), RunEnd.ReachedEnd, "Information [Reparo.run] The run ended: completed after Recovery recovery-1 (case_id=1)", true },
        { Recovered(Failed), RunEnd.Failure, "Error [Reparo.run] The run ended: continuation_failed after Recovery recovery-1 (case_id=1)", false },
        { Recovered(Failed), RunEnd.BusinessException, "Error [Reparo.run] The run ended: business_exception after Recovery recovery-1 (case_id=1)", false },
        { Finished, RunEnd.Failure, "Error [Reparo.run] The run ended: continuation_failed after Recovery recovery-1 (case_id=1)", false },
        { NotRecovered, RunEnd.Failure, "Error [Reparo.run] The run ended: recovery_failed after Recovery recovery-1 (case_id=1)", false },
        { NotRecovered, RunEnd.ReachedEnd, "Information [Reparo.run] The run ended: completed after Recovery recovery-1 (case_id=1)", true },
        { Recovered("Main-ReparoEvent_9"), RunEnd.Failure, "Error [Reparo.run] The run ended: continuation_rejected after Recovery recovery-1 (case_id=1)", false },
        { new(RecoveryEnding.KeyRejected), RunEnd.Failure, "Error [Reparo.run] The run ended: local (case_id=1)", null },
        { new(RecoveryEnding.Unavailable), RunEnd.Failure, "Error [Reparo.run] The run ended: recovery_unavailable (case_id=1)", null },
        { new(RecoveryEnding.PayloadRejected), RunEnd.Failure, "Error [Reparo.run] The run ended: recovery_unavailable/payload_rejected (case_id=1)", null },
        { new(RecoveryEnding.TimedOut), RunEnd.Failure, "Error [Reparo.run] The run ended: recovery_unavailable/timeout (case_id=1)", null },
        { new(RecoveryEnding.SessionLost), RunEnd.Failure, "Error [Reparo.run] The run ended: local (case_id=1)", null },
    };

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task EachRunWritesOneOutcomeLineAndReportsOnlyAfterADone(RecoveryEnd? answer, RunEnd end, string outcomeLine, bool? reportedSuccess)
    {
        var run = NewRun();
        if (answer is not null)
        {
            reparo.Answer = answer;
            await run.RecoveryOf(Failed, Missing)!(default);
        }

        await run.EndAsync(end);

        Assert.Equal(outcomeLine, Assert.Single(logged, line => line.Contains("[Reparo.run]", StringComparison.Ordinal)));
        Assert.Equal(reportedSuccess is { } success ? new[] { ("recovery-1", success) } : Array.Empty<(string, bool)>(), reparo.Reports);
    }

    [Fact]
    public async Task AClientThatThrowsLeavesReparoUnavailable()
    {
        reparo.RecoveryThrows = new InvalidOperationException();
        var run = NewRun();

        await run.RecoveryOf(Failed, Missing)!(default);
        await run.EndAsync(RunEnd.Failure);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
        Assert.Contains("Error [Reparo.run] The run ended: recovery_unavailable (case_id=1)", logged);
    }

    public static TheoryData<string> RecoveryEnds => new() { "answered", "client threw", "canceled" };

    [Theory]
    [MemberData(nameof(RecoveryEnds))]
    public async Task WhatReparoHeldIsReleasedHoweverTheRecoveryEnds(string end)
    {
        reparo.Answer = Recovered(Failed);
        reparo.RecoveryThrows = end == "client threw" ? new InvalidOperationException() : null;
        var run = NewRun();

        await run.RecoveryOf(Failed, Missing)!(new CancellationToken(canceled: end == "canceled"));

        Assert.Equal(1, vision.Released);
    }

    [Fact]
    public async Task ModalitiesThatCannotStartLeaveReparoUnavailable()
    {
        var run = new Run(Process, reparo, _ => throw new InvalidOperationException(), (level, message) => logged.Add($"{level} {message}"));

        await run.RecoveryOf(Failed, Missing)!(default);
        await run.EndAsync(RunEnd.Failure);

        Assert.Empty(reparo.Payloads);
        Assert.Contains($"Warning [Reparo.recovery] No Recovery: InvalidOperationException {Where}", logged);
        Assert.Contains("Error [Reparo.run] The run ended: recovery_unavailable (case_id=1)", logged);
    }

    [Fact]
    public void AnEventMissingFromTheDefinitionIsNotHandedOver()
    {
        Assert.Null(NewRun().RecoveryOf("Main-ReparoEvent_9", Missing));
    }

    [Fact]
    public async Task ASecondFailureIsNeverHandedOver()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        await run.RecoveryOf(Failed, Missing)!(default);

        Assert.Null(run.RecoveryOf(Failed, Missing));
        Assert.Equal($"Information [Reparo.recovery] Not handed to Reparo: the run already had its one Recovery {Where}", logged.Last());
    }

    public static TheoryData<FailureKind, string> KindsReparoNeverGets => new()
    {
        { FailureKind.ProcessBug, "it is a Process bug" },
        { FailureKind.InfrastructureFailure, "it is an Infrastructure failure" },
        { FailureKind.BusinessException, "it is a business exception" },
    };

    [Theory]
    [MemberData(nameof(KindsReparoNeverGets))]
    public void OnlyAUiFailureIsHandedOver(FailureKind kind, string reason)
    {
        var run = NewRun();

        Assert.Null(run.RecoveryOf(Failed, new Failure(kind)));
        Assert.Equal(new[] { $"Information [Reparo.recovery] Not handed to Reparo: {reason} {Where}" }, logged);
    }

    public static TheoryData<bool, bool, string> NotRecoverable => new()
    {
        { false, true, "Activity 'Approve the request' is not recoverable" },
        { false, false, "Activity 'Approve the request' is not recoverable" },
        { true, false, "the Event is not recoverable" },
    };

    [Theory]
    [MemberData(nameof(NotRecoverable))]
    public void AnEventCantOptBackInInsideAnActivityThatOptedOut(bool activity, bool failedEvent, string reason)
    {
        var run = NewRun();
        run.SetRecoverable("Main-ReparoActivity_1", activity);
        run.SetRecoverable(Failed, failedEvent);

        Assert.Null(run.RecoveryOf(Failed, Missing));
        Assert.Equal(new[] { $"Information [Reparo.recovery] Not handed to Reparo: {reason} {Where}" }, logged);
    }

    [Fact]
    public void AnActivityThatStartsAgainRecoverableHandsOverAgain()
    {
        var run = NewRun();
        run.SetRecoverable("Main-ReparoActivity_1", false);
        run.SetRecoverable("Main-ReparoActivity_1", true);

        Assert.NotNull(run.RecoveryOf(Failed, Missing));
    }

    public static TheoryData<ErrorCode, string, string> Codes => new()
    {
        { ErrorCode.UiElementTimeout, "UiElementTimeout", "The UI element this Event acts on did not appear in time." },
        { ErrorCode.UiElementAmbiguous, "UiElementAmbiguous", "More than one UI element matches the one this Event acts on." },
        { ErrorCode.UiActionFailed, "UiActionFailed", "A UI action in this Event failed." },
        { ErrorCode.ExpectationNotMet, "ExpectationNotMet", "The UI is not in the state a check in this Event expects." },
    };

    [Theory]
    [MemberData(nameof(Codes))]
    public async Task ReparoGetsTheFailuresCodeAndAFixedSentenceForIt(ErrorCode code, string sent, string description)
    {
        await NewRun().RecoveryOf(Failed, new Failure(FailureKind.UiFailure, code))!(default);

        var failed = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("errored_act");
        Assert.Equal(sent, failed.GetProperty("error_code").GetString());
        Assert.Equal(description, failed.GetProperty("error_description").GetString());
    }

    public static TheoryData<Exception> ReportFailures => new() { new HttpRequestException(), new TaskCanceledException() };

    [Theory]
    [MemberData(nameof(ReportFailures))]
    public async Task AReportThatFailsOrTimesOutIsLoggedAndNeverSentAgain(Exception failure)
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        await run.RecoveryOf(Failed, Missing)!(default);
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
        await NewRun().RecoveryOf(Failed, Missing)!(default);

        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        Assert.Equal(2, payload.GetProperty("contract_version").GetInt32());
        Assert.Equal("Approve a spending request", payload.GetProperty("task_name").GetString());
        Assert.Equal("Approve the request", payload.GetProperty("recovery_task").GetString());
        var failed = payload.GetProperty("errored_act");
        Assert.Equal("Main-ReparoActivity_1", failed.GetProperty("activity_id").GetString());
        Assert.Equal("Confirm the approval", failed.GetProperty("event_name").GetString());
        Assert.Equal(Failed, failed.GetProperty("model_event_id").GetString());
        var capabilities = payload.GetProperty("capabilities");
        Assert.Equal(new[] { "vision" }, capabilities.GetProperty("modalities").EnumerateArray().Select(modality => modality.GetString()));
        Assert.False(capabilities.GetProperty("ocr").GetBoolean());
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

        await run.RecoveryOf(Failed, Missing)!(default);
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

    private Run NewRun() => new(Process, reparo, _ => new Modalities(vision), (level, message) => logged.Add($"{level} {message}"));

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
}
