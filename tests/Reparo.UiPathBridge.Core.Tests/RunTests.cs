using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

public class RunTests
{
    private const string First = "Main-ReparoTask_1";
    private const string Failed = "Main-ReparoTask_2";
    private const string Where = "(case_id=1, activity_id=Main-ReparoActivity_1, task_id=Main-ReparoTask_2, loop_iteration=[])";

    private static readonly BlockDefinition Process = Blocks.Sequence(
        "Main-ReparoProcess_1",
        "Approve a spending request",
        Blocks.Sequence("Main-ReparoActivity_1", "Approve the request", Blocks.Task(First, "Write the reason"), Blocks.Task(Failed, "Confirm the approval")));

    private static readonly ModelExport Model = new(ModelFormat.Bpmn, new WorkflowFile(@"C:\project", "Main.xaml"));

    private static readonly Failure ElementMissing = new(FailureKind.UiFailure, new(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException)."));

    private static readonly DateTimeOffset At = new(2026, 12, 10, 8, 30, 15, 250, TimeSpan.Zero);
    private static readonly FakeUiPathActivity Click = FakeUiPathActivity.Modern("NClick", "'Approve'");

    private readonly ScriptedReparo reparo = new();
    private readonly FakeModality vision = new();
    private readonly List<string> logged = new();
    private volatile bool jobStopping;

    // What a job's logs show at the UiPath Robot's default level.
    private IEnumerable<string> ShownAtInformation => logged.Where(line => !line.StartsWith("Verbose ", StringComparison.Ordinal));

    [Fact]
    public async Task TheFailedTaskRunsAgainWhenReparoNamesIt()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Equal(NextStep.RunFromStart, run.StepFor(Failed));
        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
    }

    public static TheoryData<RecoveryEnd> AnswersWithNowhereToGoOn => new()
    {
        NotRecovered,
        Recovered(null),
        Recovered("Main-ReparoTask_9"),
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
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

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
        { Recovered("Main-ReparoTask_9"), RunEnd.Failure, "Error [Reparo.run] The run ended: continuation_rejected after Recovery recovery-1 (case_id=1)", false },
        { new(RecoveryEnding.KeyRejected), RunEnd.Failure, "Error [Reparo.run] The run ended: local (case_id=1)", null },
        { new(RecoveryEnding.Unavailable), RunEnd.Failure, "Error [Reparo.run] The run ended: recovery_unavailable (case_id=1)", null },
        { new(RecoveryEnding.PayloadRejected), RunEnd.Failure, "Error [Reparo.run] The run ended: recovery_unavailable/payload_rejected (case_id=1)", null },
        { new(RecoveryEnding.TimedOut), RunEnd.Failure, "Error [Reparo.run] The run ended: recovery_unavailable/timeout (case_id=1)", null },
        { new(RecoveryEnding.SessionLost), RunEnd.Failure, "Error [Reparo.run] The run ended: local (case_id=1)", null },
        { null, RunEnd.Killed, "Error [Reparo.run] The run ended: killed (case_id=1)", null },
        { Recovered(Failed), RunEnd.Killed, "Error [Reparo.run] The run ended: killed after Recovery recovery-1 (case_id=1)", false },
    };

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task EachRunWritesOneOutcomeLineAndReportsOnlyAfterADone(RecoveryEnd? answer, RunEnd end, string outcomeLine, bool? reportedSuccess)
    {
        var run = NewRun();
        run.EnterTask(Failed);
        if (answer is not null)
        {
            reparo.Answer = answer;
            await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        }

        await run.EndAsync(end);

        Assert.Equal(outcomeLine, Assert.Single(ShownAtInformation, line => line.Contains("[Reparo.run]", StringComparison.Ordinal)));
        Assert.Equal(reportedSuccess is { } success ? new[] { ("recovery-1", success) } : Array.Empty<(string, bool)>(), reparo.Reports);
    }

    [Fact]
    public async Task AKilledRunGivesUpReportingAfterTwoSeconds()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        run.EnterTask(Failed);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        reparo.ReportHangs = true;

        var took = Stopwatch.StartNew();
        await run.EndAsync(RunEnd.Killed).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.InRange(took.Elapsed, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(3));
        Assert.Equal("Warning [Reparo.report] report_result for Recovery recovery-1 failed: TaskCanceledException (case_id=1)", logged.Last());
    }

    [Fact]
    public async Task AClientThatThrowsLeavesReparoUnavailable()
    {
        reparo.RecoveryThrows = new InvalidOperationException();
        var run = NewRun();
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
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
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(new CancellationToken(canceled: end == "canceled"));

        Assert.Equal(1, vision.Released);
    }

    [Fact]
    public async Task ModalitiesThatCannotStartLeaveReparoUnavailable()
    {
        var run = new Run(Process, "1", Model, reparo, _ => throw new InvalidOperationException(), (level, message) => logged.Add($"{level} {message}"));
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        await run.EndAsync(RunEnd.Failure);

        Assert.Empty(reparo.Payloads);
        Assert.Contains($"Warning [Reparo.recovery] No Recovery: InvalidOperationException {Where}", logged);
        Assert.Contains("Error [Reparo.run] The run ended: recovery_unavailable (case_id=1)", logged);
    }

    [Fact]
    public void ATaskMissingFromTheDefinitionIsNotHandedOver()
    {
        var run = NewRun();
        run.EnterTask("Main-ReparoTask_9");

        Assert.Null(run.RecoveryOf("Main-ReparoTask_9", ElementMissing, application: null));
    }

    [Fact]
    public async Task ASecondFailureIsNeverHandedOver()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        run.EnterTask(Failed);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Null(run.RecoveryOf(Failed, ElementMissing, application: null));
        Assert.Equal($"Information [Reparo.recovery] Not handed to Reparo: the run already had its one Recovery {Where}", logged.Last());
    }

    public static TheoryData<FailureKind, string> KindsReparoNeverGets => new()
    {
        { FailureKind.ProcessBug, "it is a Process bug" },
        { FailureKind.InfrastructureFailure, "it is an Infrastructure failure" },
    };

    [Theory]
    [MemberData(nameof(KindsReparoNeverGets))]
    public void OnlyAUiFailureIsHandedOver(FailureKind kind, string reason)
    {
        var run = NewRun();
        run.EnterTask(Failed);

        Assert.Null(run.RecoveryOf(Failed, new Failure(kind), application: null));
        Assert.Equal(new[] { $"Information [Reparo.recovery] Not handed to Reparo: {reason} {Where}" }, ShownAtInformation);
    }

    public static TheoryData<bool, bool, string> NotRecoverable => new()
    {
        { false, true, "Activity 'Approve the request' is not recoverable" },
        { true, false, "the Task is not recoverable" },
    };

    [Theory]
    [MemberData(nameof(NotRecoverable))]
    public void ATaskCantOptBackInInsideAnActivityThatOptedOut(bool activity, bool failedTask, string reason)
    {
        var run = NewRun();
        run.EnterTask(Failed);
        run.SetRecoverable("Main-ReparoActivity_1", activity);
        run.SetRecoverable(Failed, failedTask);

        Assert.Null(run.RecoveryOf(Failed, ElementMissing, application: null));
        Assert.Equal(new[] { $"Information [Reparo.recovery] Not handed to Reparo: {reason} {Where}" }, ShownAtInformation);
    }

    [Fact]
    public void AUiFailureWhileTheJobIsStoppingIsNeverHandedOver()
    {
        jobStopping = true;
        var run = NewRun();
        run.EnterTask(Failed);

        Assert.Null(run.RecoveryOf(Failed, ElementMissing, application: null));
        Assert.Equal($"Information [Reparo.recovery] Not handed to Reparo: the job is stopping {Where}", logged.Last());
    }

    [Fact]
    public async Task AStopDuringARecoveryEndsItAndTheRunEndsStopped()
    {
        reparo.WaitsUntilEnded = true;
        var run = NewRun();
        run.EnterTask(Failed);

        var recovering = run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        jobStopping = true;
        await recovering.WaitAsync(TimeSpan.FromSeconds(5));
        await run.EndAsync(RunEnd.Failure);

        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
        Assert.Equal("Error [Reparo.run] The run ended: stopped (case_id=1)", logged.Last());
    }

    [Fact]
    public void AnActivityEnteredIsLoggedAtInformationInItsPasses()
    {
        var run = new Run(ReviewProcess.Definition, "1", Model, reparo, _ => new Modalities(vision), (level, message) => logged.Add($"{level} {message}"));
        run.EnterPass(ReviewProcess.Requests, 2);

        run.EnterActivity(ReviewProcess.Review);

        Assert.Equal("Information [Reparo.run] Activity 'Review the request' entered (case_id=1, activity_id=Main-ReparoActivity_2, loop_iteration=[2])", Assert.Single(logged));
    }

    public static TheoryData<string?, bool, string> EventEnds => new()
    {
        { "Over budget", false, "type_into on 'Reason', input of 11 characters" },
        { "Over budget", true, "type_into on 'Reason', input masked" },
        { null, false, "no UI action" },
    };

    [Theory]
    [MemberData(nameof(EventEnds))]
    public void AnEventIsLoggedAtTraceAsItStartsAndEndsWithItsInputOnlyByLength(string? typed, bool secret, string ending)
    {
        var process = Blocks.Sequence("Main-ReparoProcess_1", "Approve a spending request", Blocks.Sequence("Main-ReparoActivity_1", "Approve the request", Blocks.Task(First, "Write the reason", secret)));
        var run = new Run(process, "1", Model, reparo, _ => new Modalities(vision), (level, message) => logged.Add($"{level} {message}"));
        var taskEvent = run.EnterTask(First)!;
        if (typed is not null)
        {
            taskEvent.ActionSucceeded("1.5", FakeUiPathActivity.Modern("NTypeInto", "'Reason'") with { Properties = new() { ["Text"] = typed } }, typed, typed, "Spending requests", At);
        }

        run.CloseTask(First, At);

        const string Ids = $"(case_id=1, activity_id=Main-ReparoActivity_1, task_id={First}, loop_iteration=[])";
        Assert.Equal(new[] { $"Verbose [Reparo.run] Event of Task 'Write the reason' started {Ids}", $"Verbose [Reparo.run] Event of Task 'Write the reason' ended: {ending} {Ids}" }, logged);
    }

    [Fact]
    public void AnActivityThatStartsAgainRecoverableHandsOverAgain()
    {
        var run = NewRun();
        run.EnterTask(Failed);
        run.SetRecoverable("Main-ReparoActivity_1", false);
        run.SetRecoverable("Main-ReparoActivity_1", true);

        Assert.NotNull(run.RecoveryOf(Failed, ElementMissing, application: null));
    }

    public static TheoryData<ErrorCode, string> Codes => new()
    {
        { ErrorCode.UiElementTimeout, "UiElementTimeout" },
        { ErrorCode.UiElementAmbiguous, "UiElementAmbiguous" },
        { ErrorCode.UiActionFailed, "UiActionFailed" },
        { ErrorCode.ExpectationNotMet, "ExpectationNotMet" },
    };

    [Theory]
    [MemberData(nameof(Codes))]
    public async Task ReparoGetsTheFailuresCodeAndDescription(ErrorCode code, string sent)
    {
        var run = NewRun();
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, new Failure(FailureKind.UiFailure, new(code, "A UI action in this Event failed (PopupDetectedException).")), application: null)!(default);

        var failed = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("errored_act");
        Assert.Equal(sent, failed.GetProperty("error_code").GetString());
        Assert.Equal("A UI action in this Event failed (PopupDetectedException).", failed.GetProperty("error_description").GetString());
    }

    public static TheoryData<Exception> ReportFailures => new() { new HttpRequestException(), new TaskCanceledException() };

    [Theory]
    [MemberData(nameof(ReportFailures))]
    public async Task AReportThatFailsOrTimesOutIsLoggedAndNeverSentAgain(Exception failure)
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        run.EnterTask(Failed);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        reparo.ReportThrows = failure;

        await run.EndAsync(RunEnd.ReachedEnd);

        Assert.Single(reparo.Reports);
        Assert.Equal(
            new[]
            {
                "Information [Reparo.run] The run ended: completed after Recovery recovery-1 (case_id=1)",
                $"Warning [Reparo.report] report_result for Recovery recovery-1 failed: {failure.GetType().Name} (case_id=1)",
            },
            ShownAtInformation.Skip(2));
    }

    [Fact]
    public async Task ReparoGetsTheDefinitionOfEachRecoveryAction()
    {
        vision.Actions = new RecoveryActionDefinition[]
        {
            new("scroll", "Scroll the list.", ActionInput.OneOf("direction", "Where to.", "up", "down"), ActionInput.Point("point", "A point in the list.")),
            new("type_text", "Type text.", ActionInput.Text("content", "Text to type.")),
        };
        var run = NewRun();
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        var payload = JsonNode.Parse(Assert.Single(reparo.Payloads))!.AsObject();
        Assert.False(payload.ContainsKey("capabilities"));
        var expected = JsonNode.Parse("""
            [
              {
                "name": "scroll",
                "description": "Scroll the list.",
                "input_schema": {
                  "type": "object",
                  "properties": {
                    "direction": { "type": "string", "enum": ["up", "down"], "description": "Where to." },
                    "point": { "type": "object", "format": "point", "description": "A point in the list." }
                  },
                  "required": ["direction", "point"],
                  "additionalProperties": false
                }
              },
              {
                "name": "type_text",
                "description": "Type text.",
                "input_schema": {
                  "type": "object",
                  "properties": { "content": { "type": "string", "description": "Text to type." } },
                  "required": ["content"],
                  "additionalProperties": false
                }
              }
            ]
            """);
        Assert.True(JsonNode.DeepEquals(expected, payload["recovery_actions"]), payload["recovery_actions"]?.ToJsonString());
    }

    [Fact]
    public async Task ReparoGetsWhatFailedAndTheModelOfTheProcess()
    {
        var run = NewRun();
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        Assert.Equal(4, payload.GetProperty("contract_version").GetInt32());
        Assert.Equal("Approve a spending request", payload.GetProperty("process_name").GetString());
        Assert.Equal("Approve the request", payload.GetProperty("recovery_task").GetString());
        var failed = payload.GetProperty("errored_act");
        Assert.Equal("Main-ReparoActivity_1", failed.GetProperty("activity_id").GetString());
        Assert.Equal("Confirm the approval", failed.GetProperty("event_name").GetString());
        Assert.Equal(Failed, failed.GetProperty("task_id").GetString());
        Assert.Equal(
            new[]
            {
                "process-start -> Main-ReparoTask_1",
                "Main-ReparoTask_1 -> Main-ReparoTask_2",
                "Main-ReparoTask_2 -> process-end",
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
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        await run.EndAsync(RunEnd.ReachedEnd);

        Assert.Equal(
            new[]
            {
                $"Information [Reparo.recovery] UI failure handed to Reparo {Where}",
                $"Warning [Reparo.recovery] Reparo sent a message the Bridge doesn't know (news); skipped {Where}",
                $"Information [Reparo.recovery] Reparo recovered the UI: the run goes on at Task 'Confirm the approval' {Where}",
                "Information [Reparo.run] The run ended: completed after Recovery recovery-1 (case_id=1)",
                "Information [Reparo.report] report_result sent for Recovery recovery-1: success true (case_id=1)",
            },
            ShownAtInformation);
    }

    [Fact]
    public async Task TheUiLogHoldsOneEventPerCompletedTaskAndTheErroredActivityTakesTheNextNumber()
    {
        var at = new DateTimeOffset(2026, 12, 10, 9, 30, 15, 250, TimeSpan.FromHours(1));
        var typeReason = FakeUiPathActivity.Modern("NTypeInto", "'Reason'", "<wnd aaname='Decision' /><wnd ctrlname='Reason' />") with { Properties = new() { ["Text"] = "Over budget" } };
        var run = NewRun();

        run.EnterTask(First)!.ActionSucceeded("1.5", typeReason, stateBefore: "", stateAfter: "Over budget", "Spending requests", at);
        run.CloseTask(First, at.AddSeconds(2));
        run.EnterTask(Failed)!.Started(Click);
        await run.RecoveryOf(Failed, ElementMissing, "Spending requests")!(default);

        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["case_id"] = "1",
                ["activity_id"] = "Main-ReparoActivity_1",
                ["activity_name"] = "Approve the request",
                ["event_id"] = "1",
                ["event_name"] = "Write the reason",
                ["task_id"] = "Main-ReparoTask_1",
                ["action_type"] = "type_into",
                ["application"] = "Spending requests",
                ["input"] = "Over budget",
                ["ui_element_target"] = "'Reason'",
                ["ui_group"] = "Decision",
                ["timestamp"] = "2026-12-10T08:30:15.250Z",
                ["previous_state"] = "",
                ["current_state"] = "Over budget",
            },
            Assert.Single(payload.GetProperty("ui_log").EnumerateArray()).Deserialize<Dictionary<string, string?>>());
        var failed = payload.GetProperty("errored_act");
        Assert.Equal("2", failed.GetProperty("event_id").GetString());
        Assert.Equal("click", failed.GetProperty("action_type").GetString());
        Assert.Equal("Spending requests", failed.GetProperty("application").GetString());
        Assert.Equal(JsonValueKind.Null, failed.GetProperty("input").ValueKind);
    }

    [Fact]
    public async Task ATaskMissingFromTheDefinitionGetsNoEvent()
    {
        var run = NewRun();
        run.EnterTask(First)!.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        run.CloseTask("Main-ReparoTask_9", At);

        Assert.Null(run.EnterTask("Main-ReparoTask_9"));
        run.CloseTask("Main-ReparoTask_9", At);
        run.EnterTask(Failed);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Empty(JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("ui_log").EnumerateArray());
    }

    [Fact]
    public async Task AnEventThatDidNothingOnTheUiIsLoggedWithNoUiPathActivity()
    {
        var entry = await TheEventAsync(taskEvent =>
        {
            taskEvent.Started(FakeUiPathActivity.Modern("NCheckState", "'Reason'", hasOutput: true));
            taskEvent.CheckPassed();
        });

        Assert.Equal("none", entry["action_type"]);
        Assert.Equal("2026-12-10T08:30:17.250Z", entry["timestamp"]);
        Assert.All(new[] { "application", "input", "ui_element_target", "ui_group", "previous_state", "current_state" }, field => Assert.Null(entry[field]));
    }

    [Fact]
    public async Task WithNoActionAnEventLogsItsLastReadWithWhatItReadInBothStates()
    {
        var getAttribute = FakeUiPathActivity.Modern("NGetAttribute", "'Total'", hasOutput: true) with { Properties = new() { ["Attribute"] = "aaname" } };

        var entry = await TheEventAsync(taskEvent =>
        {
            taskEvent.ReadSucceeded(FakeUiPathActivity.Modern("NGetText", "'Budget'", hasOutput: true), "12 EUR", "Spending requests", At);
            taskEvent.ReadSucceeded(getAttribute, "Total", "Spending requests", At);
        });

        Assert.Equal(("get_attribute", "aaname", "'Total'", "Total", "Total"), (entry["action_type"], entry["input"], entry["ui_element_target"], entry["previous_state"], entry["current_state"]));
    }

    [Fact]
    public async Task AnEventLogsItsActionWhateverItReads()
    {
        var entry = await TheEventAsync(taskEvent =>
        {
            taskEvent.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
            taskEvent.ReadSucceeded(FakeUiPathActivity.Modern("NGetText", "'Budget'", hasOutput: true), "12 EUR", "Spending requests", At);
        });

        Assert.Equal(("click", "[Previous state unavailable]", "[Current state unavailable]"), (entry["action_type"], entry["previous_state"], entry["current_state"]));
    }

    [Fact]
    public async Task AnEventLogsItsReadWhenItsActionMayHaveFailed()
    {
        var entry = await TheEventAsync(taskEvent =>
        {
            taskEvent.ReadSucceeded(FakeUiPathActivity.Modern("NGetText", "'Budget'", hasOutput: true), "12 EUR", "Spending requests", At);
            taskEvent.ActionSucceeded("1.4", FakeUiPathActivity.Classic("Click") with { Properties = new() { ["ContinueOnError"] = "True" } }, stateBefore: null, stateAfter: null, "Spending requests", At);
        });

        Assert.Equal("get_text", entry["action_type"]);
    }

    [Fact]
    public async Task AStateIsCutTo200Characters()
    {
        var entry = await TheEventAsync(taskEvent =>
            taskEvent.ActionSucceeded("1.4", Click, stateBefore: new string('b', 201), stateAfter: new string('a', 201), "Spending requests", At));

        Assert.Equal((new string('b', 200), new string('a', 200)), (entry["previous_state"], entry["current_state"]));
    }

    [Fact]
    public async Task AnActionARetryRanAgainIsStillOneActionAndItsLastTimeIsLogged()
    {
        var entry = await TheEventAsync(taskEvent =>
        {
            taskEvent.ActionSucceeded("1.4", Click, stateBefore: "Open", stateAfter: "Open", "Spending requests", At);
            taskEvent.ActionSucceeded("1.4", Click, stateBefore: "Open", stateAfter: "Approved", "Spending requests", At);
        });

        Assert.Equal("Approved", entry["current_state"]);
    }

    [Fact]
    public void TwoUiActionsThatSucceedInOneTaskAreAProcessBug()
    {
        var run = new Run(Process, "1", Model, reparo: null, _ => new Modalities(vision), (_, _) => { });
        var taskEvent = run.EnterTask(First)!;
        taskEvent.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        taskEvent.ActionSucceeded("1.5", FakeUiPathActivity.Modern("NTypeInto", "'Reason'"), stateBefore: null, stateAfter: null, "Spending requests", At);

        var bug = Assert.Throws<ProcessBugException>(() => run.CloseTask(First, At));

        Assert.Equal("Task 'Write the reason' did two UI actions, 'click' and then 'type_into'. A Task holds one UI action: give each its own Reparo Task.", bug.Reason);
    }

    [Fact]
    public async Task AnEventReparoTookOverIsNotCheckedForTwoActions()
    {
        reparo.Answer = Finished;
        var run = NewRun();
        var taskEvent = run.EnterTask(Failed)!;
        taskEvent.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        taskEvent.ActionSucceeded("1.5", FakeUiPathActivity.Modern("NTypeInto", "'Reason'"), stateBefore: null, stateAfter: null, "Spending requests", At);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        run.CloseTask(Failed, At);
    }

    [Fact]
    public async Task TheErroredActivityIsTheUiPathUiActivityThatStartedAndDidNotSucceed()
    {
        var run = NewRun();
        var taskEvent = run.EnterTask(Failed)!;
        taskEvent.Started(Click);
        taskEvent.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        taskEvent.Started(new FakeUiPathActivity("Assign"));

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Equal("none", JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("errored_act").GetProperty("action_type").GetString());
    }

    [Fact]
    public async Task AFailedCheckIsTheErroredActivityUnderItsOwnName()
    {
        var run = NewRun();
        run.EnterTask(Failed)!.Started(FakeUiPathActivity.Modern("NCheckState", "'Approved'", hasOutput: true));

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Equal("check_state", JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("errored_act").GetProperty("action_type").GetString());
    }

    [Fact]
    public async Task ATaskThatRunsAgainAfterItsRecoveryStartsItsEventOver()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        var taskEvent = run.EnterTask(Failed)!;
        taskEvent.ActionSucceeded("1.6", FakeUiPathActivity.Modern("NKeyboardShortcuts", "'Approve'"), stateBefore: null, stateAfter: null, "Spending requests", At);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Equal(NextStep.RunFromStart, run.StepFor(Failed));
        taskEvent.ActionSucceeded("1.5", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        run.CloseTask(Failed, At);
    }

    [Theory]
    [InlineData("NTypeInto", "Text", "4321", "432", "***")]
    [InlineData("NGetAttribute", "Attribute", "text", "4321", "***")]
    [InlineData("NClick", "ClickType", "Single", null, null)]
    public async Task ReparoNeverReadsWhatASecretTaskTypedOrRead(string type, string property, string value, string? state, string? input)
    {
        var activity = FakeUiPathActivity.Modern(type, "'PIN'", hasOutput: property == "Attribute") with { Properties = new() { [property] = value } };
        var process = Blocks.Sequence("Main-ReparoProcess_1", "Sign in", Blocks.Sequence("Main-ReparoActivity_1", "Sign in", Blocks.Task(First, "Enter the PIN", secret: true), Blocks.Task(Failed, "Enter it again", secret: true)));
        var run = new Run(process, "1", Model, reparo, _ => new Modalities(vision), (_, _) => { });
        var taskEvent = run.EnterTask(First)!;
        if (activity.HasOutput)
        {
            taskEvent.ReadSucceeded(activity, state, "Spending requests", At);
        }
        else
        {
            taskEvent.ActionSucceeded("1.4", activity, state, state, "Spending requests", At);
        }

        run.CloseTask(First, At);
        run.EnterTask(Failed)!.Started(activity);
        await run.RecoveryOf(Failed, ElementMissing, "Spending requests")!(default);

        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        var entry = Assert.Single(payload.GetProperty("ui_log").EnumerateArray()).Deserialize<Dictionary<string, string?>>()!;
        Assert.Equal((input, "***", "***"), (entry["input"], entry["previous_state"], entry["current_state"]));
        Assert.Equal(("'PIN'", "root", "Spending requests"), (entry["ui_element_target"], entry["ui_group"], entry["application"]));
        Assert.Equal(input, payload.GetProperty("errored_act").GetProperty("input").GetString());
    }

    [Fact]
    public async Task ATaskThatShowsAPasswordFieldOnlyLaterHidesWhatItTypedBefore()
    {
        var types = FakeUiPathActivity.Modern("NTypeInto", "'PIN'") with { Properties = new() { ["Text"] = "4321" } };
        var run = NewRun();
        run.EnterTask(First)!.ActionSucceeded("1.4", types, stateBefore: null, stateAfter: null, "Spending requests", At);
        run.CloseTask(First, At);
        run.EnterTask(First)!.ActionSucceeded("1.4", types, stateBefore: null, stateAfter: "***", "Spending requests", At);
        run.CloseTask(First, At);
        run.EnterTask(Failed);

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        var log = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("ui_log").EnumerateArray();
        Assert.Equal(new[] { "***", "***" }, log.Select(entry => entry.GetProperty("input").GetString()));
    }

    [Theory]
    [InlineData("NClick", "ClickType", "Double", "Double")]
    [InlineData("NKeyboardShortcuts", "Shortcuts", "4 3 2 1", "***")]
    [InlineData("SendHotkey", "Key", "4", "***")]
    public async Task OnlyTypingIntoAPasswordFieldMakesATaskSecret(string type, string property, string value, string input)
    {
        var activity = FakeUiPathActivity.Modern(type, "'PIN'") with { Properties = new() { [property] = value } };

        var logged = await TheEventAsync(taskEvent => taskEvent.ActionSucceeded("1.4", activity, "***", "***", "Spending requests", At));

        Assert.Equal(input, logged["input"]);
    }

    private async Task<Dictionary<string, string?>> TheEventAsync(Action<TaskEvent> perform)
    {
        var run = NewRun();
        perform(run.EnterTask(First)!);
        run.CloseTask(First, At.AddSeconds(2));
        run.EnterTask(Failed);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        return Assert.Single(payload.GetProperty("ui_log").EnumerateArray()).Deserialize<Dictionary<string, string?>>()!;
    }

    private static RecoveryEnd NotRecovered => new(RecoveryEnding.Failed, new Done("recovery-1", ProcessFinished: false, TaskId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private static RecoveryEnd Finished => new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: true, TaskId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private static RecoveryEnd Recovered(string? taskId, params int[] passes) =>
        new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, taskId, passes, new Dictionary<string, JsonElement>()));

    private Run NewRun() => new(Process, "1", Model, reparo, _ => new Modalities(vision), (level, message) => logged.Add($"{level} {message}"), () => jobStopping);
}
