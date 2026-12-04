using System.Activities;
using System.Activities.Statements;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class RecoveryTests
{
    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly List<string> performed = new();
    private readonly ReparoEvent approve;
    private readonly ReparoProcess process;
    private readonly NodeNotFoundException failure = new();

    public RecoveryTests()
    {
        approve = new ReparoEvent { Body = new Do(Approve) };
        process = new ReparoProcess
        {
            Body =
            {
                new ReparoActivity { Body = { new ReparoEvent { Body = new Do(() => performed.Add("open")) }, approve } },
                new ReparoActivity { Body = { new ReparoEvent { Body = new Do(() => performed.Add("read")) } } },
            },
        };
    }

    [Fact]
    public void TheFailedEventRunsAgainAndTheRunGoesOn()
    {
        ReparoAnswers(new("recovery-1", Success: true, ProcessFinished: false, EventId: "Main-ReparoEvent_2"));

        RunProcess();

        Assert.Equal(new[] { "open", "approve", "approve", "read" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", true);
    }

    [Fact]
    public void AfterAFailedRecoveryTheOriginalExceptionLeavesTheProcess()
    {
        ReparoAnswers(new("recovery-1", Success: false, ProcessFinished: false, EventId: null));

        Assert.Same(failure, Assert.Throws<NodeNotFoundException>(RunProcess));
        Assert.Equal(new[] { "open", "approve" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", false);
    }

    [Fact]
    public void NoLaterEventRunsOnceReparoFinishedTheProcess()
    {
        ReparoAnswers(new("recovery-1", Success: true, ProcessFinished: true, EventId: null));

        RunProcess();

        Assert.Equal(new[] { "open", "approve" }, performed);
        reparo.Received(1).ReportAsync("recovery-1", true);
    }

    [Fact]
    public void AFailureAfterReparoFinishedTheProcessStillFailsTheRun()
    {
        ReparoAnswers(new("recovery-1", Success: true, ProcessFinished: true, EventId: null));
        var closing = new IOException();
        var card = new Sequence { Activities = { new ReparoActivity { Body = { approve } }, new Do(() => throw closing) } };
        process.Body.Clear();
        process.Body.Add(card);

        Assert.Same(closing, Assert.Throws<IOException>(RunProcess));
        reparo.Received(1).ReportAsync("recovery-1", false);
    }

    [Fact]
    public void CancelingTheRunEndsTheWaitForReparo()
    {
        reparo.RecoverAsync(default!, default).ReturnsForAnyArgs(call => NeverAnswer(call.Arg<CancellationToken>()));

        Run(new System.Activities.Statements.Parallel { CompletionCondition = true, Branches = { process, new Do(() => performed.Add("cancel")) } });

        Assert.Equal(new[] { "open", "approve", "cancel" }, performed);
    }

    private static async Task<Done?> NeverAnswer(CancellationToken cancellation)
    {
        await Task.Delay(Timeout.Infinite, cancellation);
        return null;
    }

    private void ReparoAnswers(Done? done) => reparo.RecoverAsync(default!, default).ReturnsForAnyArgs(done);

    private void RunProcess() => Run(process);

    private void Run(Activity workflow) => CompiledWorkflow.Run(workflow, idRefs: new() { [approve] = "ReparoEvent_2" }, reparo: reparo);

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
