using System.Activities;
using System.Activities.Statements;
using System.Text.Json;
using System.Xml.Linq;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.Core.Activities;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class ProcessDefinitionTests
{
    private readonly ReparoTask failing = new() { DisplayName = "Failing", Body = new Do(() => throw new NodeNotFoundException()) };

    [Fact]
    public void ReparoGetsEachBlockUnderItsId()
    {
        var activity = new ReparoActivity { Body = { failing } };

        var payload = PayloadFrom(new ReparoProcess { Body = { activity } }, @"Framework\Process.xaml", new()
        {
            [activity] = "ReparoActivity_1",
            [failing] = "ReparoTask_5",
        });

        var failed = payload.GetProperty("errored_act");
        Assert.Equal("Framework_x002F_Process-ReparoActivity_1", failed.GetProperty("activity_id").GetString());
        Assert.Equal("Framework_x002F_Process-ReparoTask_5", failed.GetProperty("task_id").GetString());
        Assert.Equal(new[] { "Framework_x002F_Process-ReparoTask_5" }, TasksIn(payload, "id"));
    }

    [Fact]
    public void GivesABlockWithoutAnIdRefAnIdOfItsOwn()
    {
        var payload = PayloadFrom(new ReparoProcess { Body = { new ReparoActivity { Body = { new ReparoTask(), failing } } } });

        Assert.Equal(2, TasksIn(payload, "id").Distinct().Count());
    }

    [Fact]
    public void LooksThroughTheScopesAroundAnActivity()
    {
        var payload = PayloadFrom(new ReparoProcess
        {
            Body =
            {
                new Card("the app", new()) { Body = new() { Handler = new Sequence { Activities = { ActivityWith("In a card") } } } },
                new TryCatch
                {
                    Try = ActivityWith("In a try"),
                    Catches = { new Catch<Exception> { Action = new() { Handler = ActivityWith("In a catch") } } },
                },
                new ReparoActivity { Body = { failing } },
            },
        });

        Assert.Equal(new[] { "In a card", "In a try", "In a catch", "Failing" }, TasksIn(payload, "name"));
    }

    [Fact]
    public void ATaskTheAuthorDisabledIsNotPartOfTheProcess()
    {
        var payload = PayloadFrom(new ReparoProcess { Body = { new CommentOut { Body = ActivityWith("Disabled") }, new ReparoActivity { Body = { failing } } } });

        Assert.Equal(new[] { "Failing" }, TasksIn(payload, "name"));
    }

    [Fact]
    public void ReparoGetsTheWorkflowFileThatRuns()
    {
        var project = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
        Directory.CreateDirectory(Path.Combine(project, "Framework"));
        File.WriteAllText(
            Path.Combine(project, @"Framework\Process.xaml"),
            @"<Activity xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities' xmlns:sap2010='http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation'>
                <ReparoTask sap2010:WorkflowViewState.IdRef='ReparoTask_5' />
              </Activity>");

        var payload = PayloadFrom(new ReparoProcess { Body = { new ReparoActivity { Body = { failing } } } }, @"Framework\Process.xaml", new() { [failing] = "ReparoTask_5" }, project);

        var block = Assert.Single(XElement.Parse(payload.GetProperty("model").GetString()!).Elements());
        Assert.Equal("Framework_x002F_Process-ReparoTask_5", Assert.Single(block.Attributes()).Value);
        Directory.Delete(project, recursive: true);
    }

    private static ReparoActivity ActivityWith(string taskName) => new() { Body = { new ReparoTask { DisplayName = taskName } } };

    private static JsonElement PayloadFrom(ReparoProcess process, string file = "Main.xaml", Dictionary<object, string>? idRefs = null, string project = @"C:\project")
    {
        var payload = "";
        var reparo = Substitute.For<IRecoveryClient>();
        reparo.RecoverAsync(Arg.Do<string>(sent => payload = sent), default!, default!, default, default).ReturnsForAnyArgs(new RecoveryEnd(RecoveryEnding.Failed));
        Assert.Throws<NodeNotFoundException>(() => CompiledWorkflow.Run(process, file, idRefs, reparo, project: project));
        return JsonDocument.Parse(payload).RootElement;
    }

    private static IEnumerable<string> TasksIn(JsonElement payload, string attribute) =>
        XDocument.Parse(payload.GetProperty("model").GetString()!).Descendants()
            .Where(element => element.Name.LocalName == "task")
            .Select(task => task.Attribute(attribute)!.Value);
}
