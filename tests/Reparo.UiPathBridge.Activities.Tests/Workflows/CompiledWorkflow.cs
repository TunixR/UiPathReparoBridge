using System.Activities;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.Robot.Activities.Api;

namespace Reparo.UiPathBridge.Activities.Tests;

internal sealed class CompiledWorkflow : Activity
{
    private CompiledWorkflow(Activity body, Dictionary<object, string> idRefs)
    {
        Implementation = () => body;
        IdRefDictionary = idRefs;
    }

    internal Dictionary<object, string> IdRefDictionary { get; }

    public static void Run(
        Activity body,
        string file = "Main.xaml",
        Dictionary<object, string>? idRefs = null,
        IRecoveryClient? reparo = null,
        List<string>? logged = null,
        string? foreground = null,
        ReadElementState? states = null,
        TimeSpan? stateReadLimit = null,
        string project = @"C:\project",
        ProjectSettings? settings = null)
    {
        var runtime = Substitute.For<IExecutorRuntime>();
        runtime.When(robot => robot.LogMessage(Arg.Any<LogMessage>())).Do(call => logged?.Add(call.Arg<LogMessage>().Message));
        runtime.RunningJobInformation.ProjectDirectory.Returns(project);
        runtime.RunningJobInformation.WorkflowFilePath.Returns(file);
        var invoker = new WorkflowInvoker(new CompiledWorkflow(body, idRefs ?? new()));
        invoker.Extensions.Add(runtime);
        settings ??= new ProjectSettings(reparo)
        {
            Variables = { ["REPARO_ROBOT_KEY"] = "robot-key" },
            Tab = { ["Reparo.Connection.BaseUrl"] = "https://reparo.example/" },
        };
        settings.Give(runtime, invoker.Extensions);

        invoker.Extensions.Add((StartModalities)(_ => new Modalities()));
        invoker.Extensions.Add((ForegroundApplication)(() => foreground));
        if (states is not null)
        {
            invoker.Extensions.Add(states);
        }

        if (stateReadLimit is { } limit)
        {
            invoker.Extensions.Add(new UiTracker(limit));
        }

        invoker.Invoke();
    }
}
