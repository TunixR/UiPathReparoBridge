using System.Text.Json;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

public class RunTests
{
    private const string Failed = "Main-ReparoEvent_2";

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
        reparo.Answer = new("recovery-1", Success: true, ProcessFinished: false, EventId: Failed);
        var run = NewRun();

        await run.RecoveryOf(Failed)!(default);

        Assert.Equal(NextStep.RunFromStart, run.StepFor(Failed));
        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
    }

    public static TheoryData<Done?> AnswersWithNowhereToGoOn => new()
    {
        null,
        new Done("recovery-1", Success: false, ProcessFinished: false, EventId: Failed),
        new Done("recovery-1", Success: false, ProcessFinished: true, EventId: null),
        new Done("recovery-1", Success: true, ProcessFinished: false, EventId: null),
        new Done("recovery-1", Success: true, ProcessFinished: false, EventId: "Main-ReparoEvent_1"),
    };

    [Theory]
    [MemberData(nameof(AnswersWithNowhereToGoOn))]
    public async Task AnyOtherAnswerGivesUp(Done? answer)
    {
        reparo.Answer = answer;
        var run = NewRun();

        await run.RecoveryOf(Failed)!(default);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
    }

    [Fact]
    public async Task AClientThatThrowsGivesUp()
    {
        reparo.Throws = new IOException();
        var run = NewRun();

        await run.RecoveryOf(Failed)!(default);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
    }

    [Fact]
    public void AnEventMissingFromTheDefinitionIsNotHandedOver()
    {
        Assert.Null(NewRun().RecoveryOf("Main-ReparoEvent_9"));
    }

    [Fact]
    public async Task ASecondFailureIsNeverHandedOver()
    {
        reparo.Answer = new("recovery-1", Success: true, ProcessFinished: false, EventId: Failed);
        var run = NewRun();
        await run.RecoveryOf(Failed)!(default);

        Assert.Null(run.RecoveryOf(Failed));
    }

    [Fact]
    public async Task ARunWithoutARecoveryReportsNothing()
    {
        await NewRun().EndAsync(completed: true);

        Assert.Empty(reparo.Reports);
    }

    [Fact]
    public async Task AReportThatCannotBeSentDoesNotChangeHowTheRunEnds()
    {
        reparo.Answer = new("recovery-1", Success: true, ProcessFinished: false, EventId: Failed);
        var run = NewRun();
        await run.RecoveryOf(Failed)!(default);
        reparo.Throws = new HttpRequestException();

        await run.EndAsync(completed: true);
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
        reparo.Answer = new("recovery-1", Success: true, ProcessFinished: false, EventId: Failed);
        var run = NewRun();

        await run.RecoveryOf(Failed)!(default);
        await run.EndAsync(completed: true);

        const string where = "(case_id=1, activity_id=Main-ReparoActivity_1, event_id=Main-ReparoEvent_2)";
        Assert.Equal(
            new[]
            {
                $"Information [Reparo.recovery] UI failure handed to Reparo {where}",
                $"Information [Reparo.recovery] Reparo recovered the UI: running the Event again {where}",
                "Information [Reparo.report] report_result sent for Recovery recovery-1: success true (case_id=1)",
            },
            logged);
    }

    private Run NewRun() => new(Process, reparo, (level, message) => logged.Add($"{level} {message}"));

    private static BlockDefinition EventOf(string id, string name) =>
        new(id, name, Shape.Event, Array.Empty<IReadOnlyList<BlockDefinition>>());

    private sealed class ScriptedReparo : IRecoveryClient
    {
        public Done? Answer { get; set; }

        public Exception? Throws { get; set; }

        public List<string> Payloads { get; } = new();

        public List<(string RecoveryId, bool Success)> Reports { get; } = new();

        public Task<Done?> RecoverAsync(string payload, CancellationToken cancellation)
        {
            Payloads.Add(payload);
            return Throws is null ? Task.FromResult(Answer) : Task.FromException<Done?>(Throws);
        }

        public Task ReportAsync(string recoveryId, bool success)
        {
            Reports.Add((recoveryId, success));
            return Throws is null ? Task.CompletedTask : Task.FromException(Throws);
        }
    }
}
