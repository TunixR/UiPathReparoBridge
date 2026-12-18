using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

public class RunTests
{
    private const string First = "Main-ReparoEvent_1";
    private const string Failed = "Main-ReparoEvent_2";
    private const string Where = "(case_id=1, activity_id=Main-ReparoActivity_1, event_id=Main-ReparoEvent_2, loop_iteration=[])";

    private static readonly BlockDefinition Process = Blocks.Sequence(
        "Main-ReparoProcess_1",
        "Approve a spending request",
        Blocks.Sequence("Main-ReparoActivity_1", "Approve the request", Blocks.Event(First, "Write the reason"), Blocks.Event(Failed, "Confirm the approval")));

    private static readonly ModelExport Model = new(ModelFormat.Bpmn, new WorkflowFile(@"C:\project", "Main.xaml"));

    private static readonly Failure ElementMissing = new(FailureKind.UiFailure, new(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException)."));

    private static readonly DateTimeOffset At = new(2026, 12, 10, 8, 30, 15, 250, TimeSpan.Zero);
    private static readonly FakeUiPathActivity Click = FakeUiPathActivity.Modern("NClick", "'Approve'");

    private readonly ScriptedReparo reparo = new();
    private readonly FakeModality vision = new();
    private readonly List<string> logged = new();

    [Fact]
    public async Task TheFailedEventRunsAgainWhenReparoNamesIt()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Equal(NextStep.RunFromStart, run.StepFor(Failed));
        Assert.Equal(NextStep.RunNextChild, run.StepFor(Failed));
    }

    public static TheoryData<RecoveryEnd> AnswersWithNowhereToGoOn => new()
    {
        NotRecovered,
        Recovered(null),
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
            await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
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

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(new CancellationToken(canceled: end == "canceled"));

        Assert.Equal(1, vision.Released);
    }

    [Fact]
    public async Task ModalitiesThatCannotStartLeaveReparoUnavailable()
    {
        var run = new Run(Process, "1", Model, reparo, _ => throw new InvalidOperationException(), (level, message) => logged.Add($"{level} {message}"));

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        await run.EndAsync(RunEnd.Failure);

        Assert.Empty(reparo.Payloads);
        Assert.Contains($"Warning [Reparo.recovery] No Recovery: InvalidOperationException {Where}", logged);
        Assert.Contains("Error [Reparo.run] The run ended: recovery_unavailable (case_id=1)", logged);
    }

    [Fact]
    public void AnEventMissingFromTheDefinitionIsNotHandedOver()
    {
        Assert.Null(NewRun().RecoveryOf("Main-ReparoEvent_9", ElementMissing, application: null));
    }

    [Fact]
    public async Task ASecondFailureIsNeverHandedOver()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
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

        Assert.Null(run.RecoveryOf(Failed, new Failure(kind), application: null));
        Assert.Equal(new[] { $"Information [Reparo.recovery] Not handed to Reparo: {reason} {Where}" }, logged);
    }

    public static TheoryData<bool, bool, string> NotRecoverable => new()
    {
        { false, true, "Activity 'Approve the request' is not recoverable" },
        { true, false, "the Event is not recoverable" },
    };

    [Theory]
    [MemberData(nameof(NotRecoverable))]
    public void AnEventCantOptBackInInsideAnActivityThatOptedOut(bool activity, bool failedEvent, string reason)
    {
        var run = NewRun();
        run.SetRecoverable("Main-ReparoActivity_1", activity);
        run.SetRecoverable(Failed, failedEvent);

        Assert.Null(run.RecoveryOf(Failed, ElementMissing, application: null));
        Assert.Equal(new[] { $"Information [Reparo.recovery] Not handed to Reparo: {reason} {Where}" }, logged);
    }

    [Fact]
    public void AnActivityThatStartsAgainRecoverableHandsOverAgain()
    {
        var run = NewRun();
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
        await NewRun().RecoveryOf(Failed, new Failure(FailureKind.UiFailure, new(code, "A UI action in this Event failed (PopupDetectedException).")), application: null)!(default);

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
            logged.Skip(2));
    }

    [Fact]
    public async Task ReparoGetsWhatFailedAndTheModelOfTheProcess()
    {
        await NewRun().RecoveryOf(Failed, ElementMissing, application: null)!(default);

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

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        await run.EndAsync(RunEnd.ReachedEnd);

        Assert.Equal(
            new[]
            {
                $"Information [Reparo.recovery] UI failure handed to Reparo {Where}",
                $"Warning [Reparo.recovery] Reparo sent a message the Bridge doesn't know (news); skipped {Where}",
                $"Information [Reparo.recovery] Reparo recovered the UI: the run goes on at Event 'Confirm the approval' {Where}",
                "Information [Reparo.run] The run ended: completed after Recovery recovery-1 (case_id=1)",
                "Information [Reparo.report] report_result sent for Recovery recovery-1: success true (case_id=1)",
            },
            logged);
    }

    [Fact]
    public async Task TheUiLogHoldsOneLoggedEventPerCompletedEventAndTheErroredActivityTakesTheNextNumber()
    {
        var at = new DateTimeOffset(2026, 12, 10, 9, 30, 15, 250, TimeSpan.FromHours(1));
        var typeReason = FakeUiPathActivity.Modern("NTypeInto", "'Reason'", "<wnd aaname='Decision' /><wnd ctrlname='Reason' />") with { Properties = new() { ["Text"] = "Over budget" } };
        var run = NewRun();

        run.EnterEvent(First).ActionSucceeded("1.5", typeReason, stateBefore: "", stateAfter: "Over budget", "Spending requests", at);
        run.CloseEvent(First, at.AddSeconds(2));
        run.EnterEvent(Failed).Started(Click);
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
                ["model_event_id"] = "Main-ReparoEvent_1",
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
    public async Task AnEventThatDidNothingOnTheUiIsLoggedWithNoUiPathActivity()
    {
        var entry = await TheLoggedEventAsync(performance =>
        {
            performance.Started(FakeUiPathActivity.Modern("NCheckState", "'Reason'", hasOutput: true));
            performance.CheckPassed();
        });

        Assert.Equal("none", entry["action_type"]);
        Assert.Equal("2026-12-10T08:30:17.250Z", entry["timestamp"]);
        Assert.All(new[] { "application", "input", "ui_element_target", "ui_group", "previous_state", "current_state" }, field => Assert.Null(entry[field]));
    }

    [Fact]
    public async Task WithNoActionAnEventLogsItsLastReadWithWhatItReadInBothStates()
    {
        var getAttribute = FakeUiPathActivity.Modern("NGetAttribute", "'Total'", hasOutput: true) with { Properties = new() { ["Attribute"] = "aaname" } };

        var entry = await TheLoggedEventAsync(performance =>
        {
            performance.ReadSucceeded(FakeUiPathActivity.Modern("NGetText", "'Budget'", hasOutput: true), "12 EUR", "Spending requests", At);
            performance.ReadSucceeded(getAttribute, "Total", "Spending requests", At);
        });

        Assert.Equal(("get_attribute", "aaname", "'Total'", "Total", "Total"), (entry["action_type"], entry["input"], entry["ui_element_target"], entry["previous_state"], entry["current_state"]));
    }

    [Fact]
    public async Task AnEventLogsItsActionWhateverItReads()
    {
        var entry = await TheLoggedEventAsync(performance =>
        {
            performance.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
            performance.ReadSucceeded(FakeUiPathActivity.Modern("NGetText", "'Budget'", hasOutput: true), "12 EUR", "Spending requests", At);
        });

        Assert.Equal(("click", "[Previous state unavailable]", "[Current state unavailable]"), (entry["action_type"], entry["previous_state"], entry["current_state"]));
    }

    [Fact]
    public async Task AStateIsCutTo200Characters()
    {
        var entry = await TheLoggedEventAsync(performance =>
            performance.ActionSucceeded("1.4", Click, stateBefore: new string('b', 201), stateAfter: new string('a', 201), "Spending requests", At));

        Assert.Equal((new string('b', 200), new string('a', 200)), (entry["previous_state"], entry["current_state"]));
    }

    [Fact]
    public async Task AnActionARetryRanAgainIsStillOneActionAndItsLastTimeIsLogged()
    {
        var entry = await TheLoggedEventAsync(performance =>
        {
            performance.ActionSucceeded("1.4", Click, stateBefore: "Open", stateAfter: "Open", "Spending requests", At);
            performance.ActionSucceeded("1.4", Click, stateBefore: "Open", stateAfter: "Approved", "Spending requests", At);
        });

        Assert.Equal("Approved", entry["current_state"]);
    }

    [Fact]
    public void TwoUiActionsThatSucceedInOneEventAreAProcessBug()
    {
        var run = new Run(Process, "1", Model, reparo: null, _ => new Modalities(vision), (_, _) => { });
        var performance = run.EnterEvent(First);
        performance.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        performance.ActionSucceeded("1.5", FakeUiPathActivity.Modern("NTypeInto", "'Reason'"), stateBefore: null, stateAfter: null, "Spending requests", At);

        var bug = Assert.Throws<ProcessBugException>(() => run.CloseEvent(First, At));

        Assert.Equal("Event 'Write the reason' did two UI actions, 'click' and then 'type_into'. An Event holds one UI action: give each its own Reparo Event.", bug.Reason);
    }

    [Fact]
    public async Task AnEventReparoTookOverIsNotCheckedForTwoActions()
    {
        reparo.Answer = Finished;
        var run = NewRun();
        var performance = run.EnterEvent(Failed);
        performance.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        performance.ActionSucceeded("1.5", FakeUiPathActivity.Modern("NTypeInto", "'Reason'"), stateBefore: null, stateAfter: null, "Spending requests", At);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        run.CloseEvent(Failed, At);
    }

    [Fact]
    public async Task TheErroredActivityIsTheUiPathUiActivityThatStartedAndDidNotSucceed()
    {
        var run = NewRun();
        var performance = run.EnterEvent(Failed);
        performance.Started(Click);
        performance.ActionSucceeded("1.4", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        performance.Started(new FakeUiPathActivity("Assign"));

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Equal("none", JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("errored_act").GetProperty("action_type").GetString());
    }

    [Fact]
    public async Task AFailedCheckIsTheErroredActivityUnderItsOwnName()
    {
        var run = NewRun();
        run.EnterEvent(Failed).Started(FakeUiPathActivity.Modern("NCheckState", "'Approved'", hasOutput: true));

        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Equal("check_state", JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement.GetProperty("errored_act").GetProperty("action_type").GetString());
    }

    [Fact]
    public async Task AnEventThatRunsAgainAfterItsRecoveryStartsItsPerformanceOver()
    {
        reparo.Answer = Recovered(Failed);
        var run = NewRun();
        var performance = run.EnterEvent(Failed);
        performance.ActionSucceeded("1.6", FakeUiPathActivity.Modern("NKeyboardShortcuts", "'Approve'"), stateBefore: null, stateAfter: null, "Spending requests", At);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);

        Assert.Equal(NextStep.RunFromStart, run.StepFor(Failed));
        performance.ActionSucceeded("1.5", Click, stateBefore: null, stateAfter: null, "Spending requests", At);
        run.CloseEvent(Failed, At);
    }

    [Theory]
    [InlineData("NTypeInto", "Text", "4321", "432", "***")]
    [InlineData("NGetAttribute", "Attribute", "text", "4321", "***")]
    [InlineData("NClick", "ClickType", "Single", null, null)]
    public async Task ReparoNeverReadsWhatASecretEventTypedOrRead(string type, string property, string value, string? state, string? input)
    {
        var activity = FakeUiPathActivity.Modern(type, "'PIN'", hasOutput: property == "Attribute") with { Properties = new() { [property] = value } };
        var process = Blocks.Sequence("Main-ReparoProcess_1", "Sign in", Blocks.Sequence("Main-ReparoActivity_1", "Sign in", Blocks.Event(First, "Enter the PIN", secret: true), Blocks.Event(Failed, "Enter it again", secret: true)));
        var run = new Run(process, "1", Model, reparo, _ => new Modalities(vision), (_, _) => { });
        var performance = run.EnterEvent(First);
        if (activity.HasOutput)
        {
            performance.ReadSucceeded(activity, state, "Spending requests", At);
        }
        else
        {
            performance.ActionSucceeded("1.4", activity, state, state, "Spending requests", At);
        }

        run.CloseEvent(First, At);
        run.EnterEvent(Failed).Started(activity);
        await run.RecoveryOf(Failed, ElementMissing, "Spending requests")!(default);

        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        var entry = Assert.Single(payload.GetProperty("ui_log").EnumerateArray()).Deserialize<Dictionary<string, string?>>()!;
        Assert.Equal((input, "***", "***"), (entry["input"], entry["previous_state"], entry["current_state"]));
        Assert.Equal(("'PIN'", "root", "Spending requests"), (entry["ui_element_target"], entry["ui_group"], entry["application"]));
        Assert.Equal(input, payload.GetProperty("errored_act").GetProperty("input").GetString());
    }

    private async Task<Dictionary<string, string?>> TheLoggedEventAsync(Action<EventPerformance> perform)
    {
        var run = NewRun();
        perform(run.EnterEvent(First));
        run.CloseEvent(First, At.AddSeconds(2));
        run.EnterEvent(Failed);
        await run.RecoveryOf(Failed, ElementMissing, application: null)!(default);
        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        return Assert.Single(payload.GetProperty("ui_log").EnumerateArray()).Deserialize<Dictionary<string, string?>>()!;
    }

    private static RecoveryEnd NotRecovered => new(RecoveryEnding.Failed, new Done("recovery-1", ProcessFinished: false, EventId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private static RecoveryEnd Finished => new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: true, EventId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private static RecoveryEnd Recovered(string? eventId, params int[] passes) =>
        new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, eventId, passes, new Dictionary<string, JsonElement>()));

    private Run NewRun() => new(Process, "1", Model, reparo, _ => new Modalities(vision), (level, message) => logged.Add($"{level} {message}"));
}
