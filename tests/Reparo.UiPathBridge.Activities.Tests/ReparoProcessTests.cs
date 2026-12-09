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

    private static ReparoEvent EventThat(Action does) => new() { Body = new Do(does) };
}
