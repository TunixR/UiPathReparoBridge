using NSubstitute;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities.Tests;

public class ReparoProcessTests
{
    [Fact]
    public void RunsItsTasksInOrder()
    {
        var run = new List<string>();
        var process = new ReparoProcess
        {
            Body =
            {
                new ReparoActivity { Body = { TaskThat(() => run.Add("open")), TaskThat(() => run.Add("read")) } },
                new ReparoActivity { Body = { TaskThat(() => run.Add("approve")) } },
            },
        };

        CompiledWorkflow.Run(process);

        Assert.Equal(new[] { "open", "read", "approve" }, run);
    }

    [Fact]
    public void EachActivityItEntersIsLogged()
    {
        var logged = new List<string>();
        var process = new ReparoProcess { Body = { new ReparoActivity { DisplayName = "Open the request", Body = { TaskThat(() => { }) } } } };

        CompiledWorkflow.Run(process, logged: logged);

        Assert.Contains(logged, line => line.StartsWith($"[Reparo.run] Activity 'Open the request' entered (case_id={CompiledWorkflow.JobKey}, activity_id=", StringComparison.Ordinal));
    }

    [Fact]
    public void AnExceptionThatIsNoUiFailureNeverGoesToReparoAndEndsTheRun()
    {
        var thrown = new InvalidOperationException();
        var laterTaskRan = false;
        var reparo = Substitute.For<IRecoveryClient>();
        var process = new ReparoProcess
        {
            Body =
            {
                new ReparoActivity { Body = { TaskThat(() => throw thrown), TaskThat(() => laterTaskRan = true) } },
                new ReparoActivity { Body = { TaskThat(() => laterTaskRan = true) } },
            },
        };

        var escaped = Record.Exception(() => CompiledWorkflow.Run(process, reparo: reparo));

        Assert.Same(thrown, escaped);
        Assert.False(laterTaskRan);
        reparo.DidNotReceiveWithAnyArgs().RecoverAsync(default!, default!, default!, default, default);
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
        var taskRan = false;
        var process = ProcessWithCaseId(() => throw thrown, () => taskRan = true);

        var escaped = Record.Exception(() => CompiledWorkflow.Run(process, logged: logged));

        Assert.Same(thrown, escaped);
        Assert.False(taskRan);
        Assert.Equal($"[Reparo.run] The run ended: local (case_id={CompiledWorkflow.JobKey})", OutcomeLine(logged));
    }

    private static ReparoProcess ProcessWithCaseId(Func<string> caseId, Action? does = null) =>
        new() { CaseId = new Gives<string>(caseId), Body = { new ReparoActivity { Body = { TaskThat(does ?? (() => { })) } } } };

    private static string OutcomeLine(List<string> logged) => Assert.Single(logged, line => line.StartsWith("[Reparo.run] The run ended", StringComparison.Ordinal));

    private static ReparoTask TaskThat(Action does) => new() { Body = new Do(does) };
}
