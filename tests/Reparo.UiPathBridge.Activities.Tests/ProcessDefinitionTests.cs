using System.Activities;
using System.Activities.Statements;
using System.Text.Json;
using System.Xml.Linq;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class ProcessDefinitionTests
{
    private readonly ReparoEvent failing = new() { DisplayName = "Failing", Body = new Do(() => throw new NodeNotFoundException()) };

    [Fact]
    public void ReparoGetsEachBlockUnderItsId()
    {
        var activity = new ReparoActivity { Body = { failing } };

        var payload = PayloadFrom(new ReparoProcess { Body = { activity } }, @"Framework\Process.xaml", new()
        {
            [activity] = "ReparoActivity_1",
            [failing] = "ReparoEvent_5",
        });

        var failed = payload.GetProperty("errored_act");
        Assert.Equal("Framework_x002F_Process-ReparoActivity_1", failed.GetProperty("activity_id").GetString());
        Assert.Equal("Framework_x002F_Process-ReparoEvent_5", failed.GetProperty("model_event_id").GetString());
        Assert.Equal(new[] { "Framework_x002F_Process-ReparoEvent_5" }, EventsIn(payload, "id"));
    }

    [Fact]
    public void GivesABlockWithoutAnIdRefAnIdOfItsOwn()
    {
        var payload = PayloadFrom(new ReparoProcess { Body = { new ReparoActivity { Body = { new ReparoEvent(), failing } } } });

        Assert.Equal(2, EventsIn(payload, "id").Distinct().Count());
    }

    [Fact]
    public void LooksThroughTheScopesAroundAnActivity()
    {
        var payload = PayloadFrom(new ReparoProcess
        {
            Body =
            {
                new Card { Body = new() { Handler = new Sequence { Activities = { ActivityWith("In a card") } } } },
                new TryCatch
                {
                    Try = ActivityWith("In a try"),
                    Catches = { new Catch<Exception> { Action = new() { Handler = ActivityWith("In a catch") } } },
                },
                new ReparoActivity { Body = { failing } },
            },
        });

        Assert.Equal(new[] { "In a card", "In a try", "In a catch", "Failing" }, EventsIn(payload, "name"));
    }

    private static ReparoActivity ActivityWith(string eventName) => new() { Body = { new ReparoEvent { DisplayName = eventName } } };

    private static JsonElement PayloadFrom(ReparoProcess process, string file = "Main.xaml", Dictionary<object, string>? idRefs = null)
    {
        var payload = "";
        var reparo = Substitute.For<IRecoveryClient>();
        reparo.RecoverAsync(Arg.Do<string>(sent => payload = sent), default!, default!, default).ReturnsForAnyArgs(new RecoveryEnd(RecoveryEnding.Failed));
        Assert.Throws<NodeNotFoundException>(() => CompiledWorkflow.Run(process, file, idRefs, reparo));
        return JsonDocument.Parse(payload).RootElement;
    }

    private static IEnumerable<string> EventsIn(JsonElement payload, string attribute) =>
        XDocument.Parse(payload.GetProperty("model").GetString()!).Descendants()
            .Where(element => element.Name.LocalName == "task")
            .Select(task => task.Attribute(attribute)!.Value);

    private sealed class Card : NativeActivity
    {
        public ActivityAction Body { get; set; } = new();

        protected override void Execute(NativeActivityContext context) => context.ScheduleAction(Body);
    }
}
