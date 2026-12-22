using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Tests;

public class SubprocessTests
{
    private const string SignIn = "Main-ReparoSubprocess_1";
    private const string Approve = "Main-ReparoTask_1";
    private const string Where = $"(case_id=1, activity_id=Main-ReparoActivity_1, task_id={SignIn}, loop_iteration=[])";
    private const string OwnRunHadIt = "the run of a file it invoked already had it";
    private const string OwnRunRecovers = "the file it invokes recovers its own failures";
    private const string IsolatedHidesIt = "an Isolated invoke hides whether the run of a file it invoked already had it";

    private static readonly DateTimeOffset At = new(2026, 12, 10, 8, 30, 15, 250, TimeSpan.Zero);
    private static readonly UiError ElementMissing = new(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException).");
    private static readonly ModelExport Model = new(ModelFormat.Bpmn, new WorkflowFile(@"C:\project", "Main.xaml"));
    private static readonly FakeUiPathActivity Invoke = new("InvokeWorkflowFile", HasOutput: true) { Properties = new() { ["WorkflowFileName"] = @"Shared\SignIn.xaml" } };

    private readonly ScriptedReparo reparo = new() { Answer = new(RecoveryEnding.Unavailable) };
    private readonly List<string> logged = new();

    [Fact]
    public async Task ASubprocessLogsItsInvokeWithTheFileAsItsInput()
    {
        var run = NewRun();
        var signIn = run.EnterTask(SignIn)!;
        signIn.Started(Invoke);
        Succeed(signIn, Invoke);
        run.CloseTask(SignIn, At);
        run.EnterTask(SignIn)!.Started(Invoke);

        await run.RecoveryOf(SignIn, new Failure(FailureKind.UiFailure, ElementMissing), application: null)!(default);

        var payload = JsonDocument.Parse(Assert.Single(reparo.Payloads)).RootElement;
        var logEntry = Assert.Single(payload.GetProperty("ui_log").EnumerateArray());
        Assert.Equal(("invoke_workflow_file", @"Shared\SignIn.xaml"), (Text(logEntry, "action_type"), Text(logEntry, "input")));
        Assert.Null(Text(logEntry, "ui_element_target"));
        var failed = payload.GetProperty("errored_act");
        Assert.Equal(("invoke_workflow_file", @"Shared\SignIn.xaml"), (Text(failed, "action_type"), Text(failed, "input")));
        Assert.Contains($"Verbose [Reparo.run] Event of Task 'Sign in' ended: invoke_workflow_file, input of 18 characters {Where}", logged);
    }

    [Fact]
    public void ATaskMayInvokeAWorkflowFileNextToItsUiAction()
    {
        var run = NewRun();
        var approve = run.EnterTask(Approve)!;
        Succeed(approve, Invoke);
        Succeed(approve, FakeUiPathActivity.Modern("NClick", "'Approve'"));

        run.CloseTask(Approve, At);

        Assert.Contains(logged, line => line.Contains("ended: click on 'Approve'", StringComparison.Ordinal));
    }

    public static TheoryData<string, bool, string?, bool, string?, string?> Failures => new()
    {
        { SignIn, false, null, false, null, null },
        { SignIn, false, null, true, IsolatedHidesIt, null },
        { SignIn, false, @"Shared\SignIn.xaml", false, OwnRunHadIt, "has a Reparo Process, but the Subprocess isn't Instrumented" },
        { SignIn, false, @"Shared\EnterPin.xaml", false, OwnRunHadIt, null },
        { SignIn, true, @" shared\signin", false, OwnRunHadIt, null },
        { SignIn, true, null, false, OwnRunRecovers, "has no Reparo Process around what failed, but the Subprocess is Instrumented" },
        { SignIn, true, @"Shared\EnterPin.xaml", false, OwnRunHadIt, "has no Reparo Process around what failed, but the Subprocess is Instrumented" },
        { SignIn, true, null, true, OwnRunRecovers, null },
        { Approve, false, @"Shared\SignIn.xaml", false, OwnRunHadIt, null },
        { Approve, false, null, true, IsolatedHidesIt, null },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public void AFailureAnInvokedFilesRunMayHaveHadIsNotHandedOverAndAContradictedInstrumentedIsAWarning(
        string task, bool instrumented, string? escapedFrom, bool crossedIsolated, string? refusal, string? contradiction)
    {
        var run = NewRun(instrumented);
        run.EnterTask(task)!.Started(Invoke);

        var recovery = run.RecoveryOf(task, new Failure(FailureKind.UiFailure, ElementMissing) { EscapedFrom = escapedFrom, CrossedIsolated = crossedIsolated }, application: null);

        Assert.Equal(refusal is null, recovery is not null);
        var where = Where.Replace(SignIn, task, StringComparison.Ordinal);
        Assert.Equal(
            new[]
            {
                contradiction is null ? null : $"Warning [Reparo.recovery] The file Subprocess 'Sign in' invokes {contradiction} {where}",
                refusal is null ? null : $"Information [Reparo.recovery] Not handed to Reparo: {refusal} {where}",
            }.OfType<string>(),
            logged.Where(line => !line.StartsWith("Verbose ", StringComparison.Ordinal)));
    }

    [Fact]
    public void AProcessBugOfTheInvokeItselfDoesNotContradictInstrumented()
    {
        var run = NewRun(instrumented: true);
        run.EnterTask(SignIn)!.Started(Invoke);

        Assert.Null(run.RecoveryOf(SignIn, new Failure(FailureKind.ProcessBug), application: null));

        Assert.DoesNotContain(logged, line => line.StartsWith("Warning ", StringComparison.Ordinal));
    }

    private static void Succeed(TaskEvent taskEvent, FakeUiPathActivity activity)
    {
        if (taskEvent.KindOf(activity) == UiPathActivityKind.Action)
        {
            taskEvent.ActionSucceeded(activity.TypeName, activity, stateBefore: null, stateAfter: null, "Spending requests", At);
        }
    }

    private static string? Text(JsonElement entry, string field) => entry.GetProperty(field).GetString();

    private Run NewRun(bool instrumented = false)
    {
        var process = Blocks.Sequence(
            "Main-ReparoProcess_1",
            "File the expenses",
            Blocks.Sequence("Main-ReparoActivity_1", "File the report", Blocks.Subprocess(SignIn, "Sign in", "Shared_x002F_SignIn", instrumented), Blocks.Task(Approve, "Approve")));
        return new(process, "1", Model, reparo, _ => new Modalities(new FakeModality()), (level, message) => logged.Add($"{level} {message}"));
    }
}
