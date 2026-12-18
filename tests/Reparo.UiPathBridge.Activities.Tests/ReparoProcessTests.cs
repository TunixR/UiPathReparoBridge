using NSubstitute;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities.Tests;

public class ReparoProcessTests
{
    [Fact]
    public void RunsItsEventsInOrder()
    {
        var run = new List<string>();
        var process = new ReparoProcess
        {
            Body =
            {
                new ReparoActivity { Body = { EventThat(() => run.Add("open")), EventThat(() => run.Add("read")) } },
                new ReparoActivity { Body = { EventThat(() => run.Add("approve")) } },
            },
        };

        CompiledWorkflow.Run(process);

        Assert.Equal(new[] { "open", "read", "approve" }, run);
    }

    [Fact]
    public void AnExceptionThatIsNoUiFailureNeverGoesToReparoAndEndsTheRun()
    {
        var thrown = new InvalidOperationException();
        var laterEventRan = false;
        var reparo = Substitute.For<IRecoveryClient>();
        var process = new ReparoProcess
        {
            Body =
            {
                new ReparoActivity { Body = { EventThat(() => throw thrown), EventThat(() => laterEventRan = true) } },
                new ReparoActivity { Body = { EventThat(() => laterEventRan = true) } },
            },
        };

        var escaped = Record.Exception(() => CompiledWorkflow.Run(process, reparo: reparo));

        Assert.Same(thrown, escaped);
        Assert.False(laterEventRan);
        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default);
    }

    [Fact]
    public void TheCaseIdIsWhatItsExpressionGives()
    {
        var logged = new List<string>();
        var process = ProcessWithCaseId(() => "INV-42");

        CompiledWorkflow.Run(process, logged: logged);

        Assert.Equal("[Reparo.run] The run ended: completed (case_id=INV-42)", OutcomeLine(logged));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void ABlankCaseIdIsTheJobKey(string? given)
    {
        var logged = new List<string>();
        var process = ProcessWithCaseId(() => given!);

        CompiledWorkflow.Run(process, logged: logged);

        Assert.Equal($"[Reparo.run] The run ended: completed (case_id={CompiledWorkflow.JobKey})", OutcomeLine(logged));
    }

    [Fact]
    public void ACaseIdThatThrowsEndsTheRunLocalAndTheExceptionLeavesTheProcess()
    {
        var thrown = new KeyNotFoundException();
        var logged = new List<string>();
        var eventRan = false;
        var process = ProcessWithCaseId(() => throw thrown, () => eventRan = true);

        var escaped = Record.Exception(() => CompiledWorkflow.Run(process, logged: logged));

        Assert.Same(thrown, escaped);
        Assert.False(eventRan);
        Assert.Equal($"[Reparo.run] The run ended: local (case_id={CompiledWorkflow.JobKey})", OutcomeLine(logged));
    }

    private static ReparoProcess ProcessWithCaseId(Func<string> caseId, Action? does = null) =>
        new() { CaseId = new Gives<string>(caseId), Body = { new ReparoActivity { Body = { EventThat(does ?? (() => { })) } } } };

    private static string OutcomeLine(List<string> logged) => Assert.Single(logged, line => line.StartsWith("[Reparo.run] The run ended", StringComparison.Ordinal));

    private static ReparoEvent EventThat(Action does) => new() { Body = new Do(does) };
}
