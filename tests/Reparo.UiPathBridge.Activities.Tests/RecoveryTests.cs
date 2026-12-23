using System.Activities;
using System.Activities.Expressions;
using System.Activities.Statements;
using System.Text.Json;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.Core;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class RecoveryTests
{
    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly List<string> performed = new();
    private readonly ReparoTask approve;
    private readonly ReparoProcess process;
    private readonly NodeNotFoundException failure = new();
    private readonly List<string> logged = new();
    private Action read;

    public RecoveryTests()
    {
        read = () => performed.Add("read");
        approve = new ReparoTask { Body = new Do(Approve) };
        process = new ReparoProcess
        {
            Body =
            {
                new ReparoActivity { Body = { new ReparoTask { Body = new Do(() => performed.Add("open")) }, approve } },
                new ReparoActivity { Body = { new ReparoTask { Body = new Do(() => read()) } } },
            },
        };
    }

    [Fact]
    public void TheFailedTaskRunsAgainAndTheRunGoesOn()
    {
        ReparoAnswers(Recovered("Main-ReparoTask_2"));

        RunProcess();

        Assert.Equal(new[] { "open", "approve", "approve", "read" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", true, Arg.Any<CancellationToken>());
        Assert.Equal($"[Reparo.run] The run ended: completed after Recovery recovery-1 (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    [Fact]
    public void AfterAFailedRecoveryTheOriginalExceptionLeavesTheProcess()
    {
        ReparoAnswers(NotRecovered);

        Assert.Same(failure, Assert.Throws<NodeNotFoundException>(RunProcess));
        Assert.Equal(new[] { "open", "approve" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void NoLaterTaskRunsOnceReparoFinishedTheProcess()
    {
        ReparoAnswers(Finished);

        RunProcess();

        Assert.Equal(new[] { "open", "approve" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void AFailureAfterReparoFinishedTheProcessStillFailsTheRun()
    {
        ReparoAnswers(Finished);
        var closing = new IOException();
        var guarded = new TryCatch { Try = new ReparoActivity { Body = { approve } }, Finally = new Do(() => throw closing) };
        process.Body.Clear();
        process.Body.Add(guarded);

        Assert.Same(closing, Assert.Throws<IOException>(RunProcess));
        reparo.Received(1).ReportAsync("recovery-1", false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ABusinessExceptionAfterARecoveryPassesThroughAndReportsFailure()
    {
        ReparoAnswers(Recovered("Main-ReparoTask_2"));
        var rejected = new BusinessRuleException();
        read = () => throw rejected;

        Assert.Same(rejected, Assert.Throws<BusinessRuleException>(RunProcess));
        reparo.Received(1).ReportAsync("recovery-1", false, Arg.Any<CancellationToken>());
        Assert.Equal($"[Reparo.run] The run ended: business_exception after Recovery recovery-1 (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    [Fact]
    public void AUiFailureAfterAContinuationIsNeverHandedOver()
    {
        ReparoAnswers(Recovered("Main-ReparoTask_2"));
        var later = new NodeNotFoundException();
        read = () => throw later;

        Assert.Same(later, Assert.Throws<NodeNotFoundException>(RunProcess));
        reparo.ReceivedWithAnyArgs(1).RecoverAsync(default!, default!, default!, default, default);
        reparo.Received(1).ReportAsync("recovery-1", false, Arg.Any<CancellationToken>());
        Assert.Equal($"[Reparo.run] The run ended: continuation_failed after Recovery recovery-1 (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    [Theory]
    [InlineData("Approve the spending request", "Approve the spending request")]
    [InlineData(" ", "Approve")]
    public void ReparoGetsTheActivitysRecoveryTaskOrElseItsName(string task, string sent)
    {
        var payload = "";
        reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(call =>
        {
            payload = call.ArgAt<string>(0);
            return NotRecovered;
        });
        var activity = (ReparoActivity)process.Body[0];
        activity.DisplayName = "Approve";
        activity.RecoveryTask = task;

        Assert.Throws<NodeNotFoundException>(RunProcess);

        Assert.Equal(sent, JsonDocument.Parse(payload).RootElement.GetProperty("recovery_task").GetString());
    }

    public static TheoryData<string> OptedOut => new() { "Activity", "Task" };

    [Theory]
    [MemberData(nameof(OptedOut))]
    public void AUiFailureWhereRecoverableGivesFalseIsNeverHandedOver(string block)
    {
        var no = new InArgument<bool>(new LambdaValue<bool>(_ => false));
        if (block == "Activity")
        {
            ((ReparoActivity)process.Body[0]).Recoverable = no;
        }
        else
        {
            approve.Recoverable = no;
        }

        Assert.Same(failure, Assert.Throws<NodeNotFoundException>(RunProcess));
        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public void AProcessBugInATaskIsNeverHandedOver()
    {
        var bug = StandIn.Of("UiPath.UIAutomationNext.Exceptions.InvalidSelectorException < UiPath.UIAutomationNext.Exceptions.UiAutomationException");
        var failing = new ReparoProcess { Body = { new ReparoActivity { Body = { new ReparoTask { Body = new Do(() => throw bug) } } } } };

        Assert.Same(bug, Record.Exception(() => CompiledWorkflow.Run(failing, reparo: reparo, logged: logged)));
        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default, default);
        Assert.Contains(logged, line => line.StartsWith("[Reparo.recovery] Not handed to Reparo: it is a Process bug", StringComparison.Ordinal));
    }

    [Fact]
    public void AKillDuringARecoveryEndsTheWaitAndTheRunWithoutRethrowing()
    {
        reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(call => NeverAnswer(call.ArgAt<CancellationToken>(4)));

        Run(Killed(process, when: Task.CompletedTask));

        Assert.Equal(new[] { "open", "approve" }, performed);
        reparo.DidNotReceiveWithAnyArgs().ReportAsync(default!, default, default);
        Assert.Equal($"[Reparo.run] The run ended: killed (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    [Fact]
    public void AKillAfterDoneReportsThatTheRunFailed()
    {
        ReparoAnswers(Recovered("Main-ReparoTask_2"));
        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Body[1] = new ReparoActivity { Body = { new ReparoTask { Body = new Awaits(cancel => { reading.SetResult(); return Task.Delay(Timeout.Infinite, cancel); }) } } };

        Run(Killed(process, when: reading.Task));

        reparo.Received(1).ReportAsync("recovery-1", false, Arg.Any<CancellationToken>());
        Assert.Equal($"[Reparo.run] The run ended: killed after Recovery recovery-1 (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    [Fact]
    public void AStopDuringARecoveryHandsTheOriginalExceptionToTheAuthor()
    {
        var job = new WorkflowRuntime();
        reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(async call =>
        {
            job.Stop = true;
            var stopped = call.ArgAt<CancellationToken>(3);
            await Task.Delay(TimeSpan.FromSeconds(10), stopped).ContinueWith(_ => { }, TaskScheduler.Default);
            return new RecoveryEnd(stopped.IsCancellationRequested ? RecoveryEnding.Stopped : RecoveryEnding.Unavailable);
        });

        Assert.Same(failure, Record.Exception(() => CompiledWorkflow.Run(process, idRefs: new() { [approve] = "ReparoTask_2" }, reparo: reparo, logged: logged, job: job)));
        Assert.Equal($"[Reparo.run] The run ended: stopped (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    // Workflow cancels the run as a Kill does once the other branch ends.
    private static System.Activities.Statements.Parallel Killed(Activity run, Task when) =>
        new() { CompletionCondition = true, Branches = { run, new Awaits(_ => when) } };

    private static async Task<RecoveryEnd> NeverAnswer(CancellationToken cancellation)
    {
        await Task.Delay(Timeout.Infinite, cancellation);
        return new(RecoveryEnding.Unavailable);
    }

    private static RecoveryEnd NotRecovered => new(RecoveryEnding.Failed, new Done("recovery-1", ProcessFinished: false, TaskId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private static RecoveryEnd Finished => new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: true, TaskId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private static RecoveryEnd Recovered(string taskId) =>
        new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, taskId, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private void ReparoAnswers(RecoveryEnd end) => reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(end);

    private string OutcomeLine() => Assert.Single(logged, line => line.StartsWith("[Reparo.run] The run ended", StringComparison.Ordinal));

    private void RunProcess() => Run(process);

    private void Run(Activity workflow) => CompiledWorkflow.Run(workflow, idRefs: new() { [approve] = "ReparoTask_2" }, reparo: reparo, logged: logged);

    private void Approve()
    {
        var failedBefore = performed.Contains("approve");
        performed.Add("approve");
        if (!failedBefore)
        {
            throw failure;
        }
    }
}
