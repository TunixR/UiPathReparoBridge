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
    private readonly ReparoEvent approve;
    private readonly ReparoProcess process;
    private readonly NodeNotFoundException failure = new();
    private readonly List<string> logged = new();
    private Action read;

    public RecoveryTests()
    {
        read = () => performed.Add("read");
        approve = new ReparoEvent { Body = new Do(Approve) };
        process = new ReparoProcess
        {
            Body =
            {
                new ReparoActivity { Body = { new ReparoEvent { Body = new Do(() => performed.Add("open")) }, approve } },
                new ReparoActivity { Body = { new ReparoEvent { Body = new Do(() => read()) } } },
            },
        };
    }

    [Fact]
    public void TheFailedEventRunsAgainAndTheRunGoesOn()
    {
        ReparoAnswers(Recovered("Main-ReparoEvent_2"));

        RunProcess();

        Assert.Equal(new[] { "open", "approve", "approve", "read" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", true);
        Assert.Equal($"[Reparo.run] The run ended: completed after Recovery recovery-1 (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    [Fact]
    public void AfterAFailedRecoveryTheOriginalExceptionLeavesTheProcess()
    {
        ReparoAnswers(NotRecovered);

        Assert.Same(failure, Assert.Throws<NodeNotFoundException>(RunProcess));
        Assert.Equal(new[] { "open", "approve" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", false);
    }

    [Fact]
    public void NoLaterEventRunsOnceReparoFinishedTheProcess()
    {
        ReparoAnswers(Finished);

        RunProcess();

        Assert.Equal(new[] { "open", "approve" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", true);
    }

    [Fact]
    public void AFailureAfterReparoFinishedTheProcessStillFailsTheRun()
    {
        ReparoAnswers(Finished);
        var closing = new IOException();
        var card = new Sequence { Activities = { new ReparoActivity { Body = { approve } }, new Do(() => throw closing) } };
        process.Body.Clear();
        process.Body.Add(card);

        Assert.Same(closing, Assert.Throws<IOException>(RunProcess));
        reparo.Received(1).ReportAsync("recovery-1", false);
    }

    [Fact]
    public void ABusinessExceptionAfterARecoveryPassesThroughAndReportsFailure()
    {
        ReparoAnswers(Recovered("Main-ReparoEvent_2"));
        var rejected = new BusinessRuleException();
        read = () => throw rejected;

        Assert.Same(rejected, Assert.Throws<BusinessRuleException>(RunProcess));
        reparo.Received(1).ReportAsync("recovery-1", false);
        Assert.Equal($"[Reparo.run] The run ended: business_exception after Recovery recovery-1 (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    [Fact]
    public void AUiFailureAfterAContinuationIsNeverHandedOver()
    {
        ReparoAnswers(Recovered("Main-ReparoEvent_2"));
        var later = new NodeNotFoundException();
        read = () => throw later;

        Assert.Same(later, Assert.Throws<NodeNotFoundException>(RunProcess));
        reparo.ReceivedWithAnyArgs(1).RecoverAsync(default!, default!, default!, default);
        reparo.Received(1).ReportAsync("recovery-1", false);
        Assert.Equal($"[Reparo.run] The run ended: continuation_failed after Recovery recovery-1 (case_id={CompiledWorkflow.JobKey})", OutcomeLine());
    }

    [Theory]
    [InlineData("Approve the spending request", "Approve the spending request")]
    [InlineData(" ", "Approve")]
    public void ReparoGetsTheActivitysRecoveryTaskOrElseItsName(string task, string sent)
    {
        var payload = "";
        reparo.RecoverAsync(default!, default!, default!, default).ReturnsForAnyArgs(call =>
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

    public static TheoryData<string> OptedOut => new() { "Activity", "Event" };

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
        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default);
    }

    [Fact]
    public void AProcessBugInAnEventIsNeverHandedOver()
    {
        var bug = StandIn.Of("UiPath.UIAutomationNext.Exceptions.InvalidSelectorException < UiPath.UIAutomationNext.Exceptions.UiAutomationException");
        var failing = new ReparoProcess { Body = { new ReparoActivity { Body = { new ReparoEvent { Body = new Do(() => throw bug) } } } } };

        Assert.Same(bug, Record.Exception(() => CompiledWorkflow.Run(failing, reparo: reparo, logged: logged)));
        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default);
        Assert.Contains(logged, line => line.StartsWith("[Reparo.recovery] Not handed to Reparo: it is a Process bug", StringComparison.Ordinal));
    }

    [Fact]
    public void CancelingTheRunEndsTheWaitForReparo()
    {
        reparo.RecoverAsync(default!, default!, default!, default).ReturnsForAnyArgs(call => NeverAnswer(call.Arg<CancellationToken>()));

        Run(new System.Activities.Statements.Parallel { CompletionCondition = true, Branches = { process, new Do(() => performed.Add("cancel")) } });

        Assert.Equal(new[] { "open", "approve", "cancel" }, performed);
    }

    private static async Task<RecoveryEnd> NeverAnswer(CancellationToken cancellation)
    {
        await Task.Delay(Timeout.Infinite, cancellation);
        return new(RecoveryEnding.Unavailable);
    }

    private static RecoveryEnd NotRecovered => new(RecoveryEnding.Failed, new Done("recovery-1", ProcessFinished: false, EventId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private static RecoveryEnd Finished => new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: true, EventId: null, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private static RecoveryEnd Recovered(string eventId) =>
        new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, eventId, Array.Empty<int>(), new Dictionary<string, JsonElement>()));

    private void ReparoAnswers(RecoveryEnd end) => reparo.RecoverAsync(default!, default!, default!, default).ReturnsForAnyArgs(end);

    private string OutcomeLine() => Assert.Single(logged, line => line.StartsWith("[Reparo.run]", StringComparison.Ordinal));

    private void RunProcess() => Run(process);

    private void Run(Activity workflow) => CompiledWorkflow.Run(workflow, idRefs: new() { [approve] = "ReparoEvent_2" }, reparo: reparo, logged: logged);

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
