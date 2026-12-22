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

    public static Guid JobKey { get; } = new("3f2c9a1e-7b4d-4e8a-9c61-0d5e2f8b7a14");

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
        ProjectSettings? settings = null,
        WorkflowRuntime? job = null,
        InvokedFiles? invokes = null)
    {
        var runtime = Substitute.For<IExecutorRuntime>();
        runtime.When(robot => robot.LogMessage(Arg.Any<LogMessage>())).Do(call => logged?.Add(call.Arg<LogMessage>().Message));
        runtime.RunningJobInformation.ProjectDirectory.Returns(project);
        runtime.RunningJobInformation.WorkflowFilePath.Returns(file);
        runtime.RunningJobInformation.JobId.Returns(JobKey);
        var invoker = new WorkflowInvoker(new CompiledWorkflow(body, idRefs ?? new()));
        invoker.Extensions.Add(runtime);
        settings ??= new ProjectSettings(reparo)
        {
            Variables = { ["REPARO_ROBOT_KEY"] = "robot-key" },
            Tab = { ["Reparo.Connection.BaseUrl"] = "https://reparo.example/" },
        };
        settings.Give(runtime, invoker.Extensions);

        invoker.Extensions.Add(job ?? new WorkflowRuntime());
        invoker.Extensions.Add((StartModalities)(_ => new Modalities()));
        invoker.Extensions.Add((ForegroundApplication)(() => foreground));
        if (invokes is not null)
        {
            invoker.Extensions.Add(invokes);
        }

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
