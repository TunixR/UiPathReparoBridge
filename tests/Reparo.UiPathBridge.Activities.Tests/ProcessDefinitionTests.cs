using System.Activities;
using System.Activities.Statements;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities.Tests;

public class ProcessDefinitionTests
{
    [Fact]
    public void HasEveryBlockUnderItsId()
    {
        var seen = new SeeDefinition();
        var reparoEvent = new ReparoEvent { DisplayName = "Click Open", Body = seen };
        var activity = new ReparoActivity { DisplayName = "Open the request", Body = { reparoEvent } };
        var process = new ReparoProcess { DisplayName = "Approve spending", Body = { activity } };

        CompiledWorkflow.Run(process, @"Framework\Process.xaml", new()
        {
            [process] = "ReparoProcess_1",
            [activity] = "ReparoActivity_1",
            [reparoEvent] = "ReparoEvent_5",
        });

        Assert.Equal(
            new[]
            {
                "Framework_x002F_Process-ReparoProcess_1: Sequence 'Approve spending'",
                "  Framework_x002F_Process-ReparoActivity_1: Sequence 'Open the request'",
                "    Framework_x002F_Process-ReparoEvent_5: Event 'Click Open'",
            },
            seen.Outline);
    }

    [Fact]
    public void GivesABlockWithoutAnIdRefAnIdOfItsOwn()
    {
        var seen = new SeeDefinition();
        var process = new ReparoProcess
        {
            Body = { new ReparoActivity { Body = { new ReparoEvent(), new ReparoEvent { Body = seen } } } },
        };

        CompiledWorkflow.Run(process);

        Assert.Equal(4, seen.Outline.Distinct().Count());
    }

    [Fact]
    public void LooksThroughTheScopesAroundAnActivity()
    {
        var seen = new SeeDefinition();
        var process = new ReparoProcess
        {
            DisplayName = "Process",
            Body =
            {
                new Card { Body = new() { Handler = new Sequence { Activities = { new ReparoActivity { DisplayName = "In a card" } } } } },
                new TryCatch
                {
                    Try = new ReparoActivity { DisplayName = "In a try", Body = { new ReparoEvent { DisplayName = "Event", Body = seen } } },
                    Catches = { new Catch<Exception> { Action = new() { Handler = new ReparoActivity { DisplayName = "In a catch" } } } },
                },
            },
        };

        CompiledWorkflow.Run(process);

        Assert.Equal(
            new[] { "'Process'", "'In a card'", "'In a try'", "'Event'", "'In a catch'" },
            seen.Outline.Select(line => line[line.IndexOf('\'')..]));
    }

    private sealed class Card : NativeActivity
    {
        public ActivityAction Body { get; set; } = new();

        protected override void Execute(NativeActivityContext context) => context.ScheduleAction(Body);
    }

    private sealed class SeeDefinition : NativeActivity
    {
        public IReadOnlyList<string> Outline { get; private set; } = Array.Empty<string>();

        protected override void Execute(NativeActivityContext context) =>
            Outline = OutlineOf((BlockDefinition)context.Properties.Find(nameof(BlockDefinition))).ToList();

        private static IEnumerable<string> OutlineOf(BlockDefinition block) =>
            block.Arms.SelectMany(arm => arm).SelectMany(OutlineOf).Select(line => "  " + line)
                .Prepend($"{block.Id}: {block.Shape} '{block.Name}'");
    }
}
