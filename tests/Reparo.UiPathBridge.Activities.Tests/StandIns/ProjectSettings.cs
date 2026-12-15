using System.Activities.Hosting;
using System.Security;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.Robot.Activities.Api;

namespace Reparo.UiPathBridge.Activities.Tests;

/// <summary>A run's settings: the Robot machine's variables, the Reparo tab and Orchestrator's Credential assets.</summary>
internal sealed class ProjectSettings
{
    public ProjectSettings(IRecoveryClient? reparo = null) => Reparo = reparo ?? Substitute.For<IRecoveryClient>();

    public Dictionary<string, string> Variables { get; } = new();

    public Dictionary<string, string> Tab { get; } = new();

    public Orchestrator Orchestrator { get; } = new();

    public List<(Uri BaseUrl, SecureString RobotKey)> Connections { get; } = new();

    public IRecoveryClient Reparo { get; }

    public void Give(IExecutorRuntime runtime, WorkflowInstanceExtensionManager extensions)
    {
        runtime.Settings.TryGetValue(Arg.Any<string>(), out Arg.Any<string>()).Returns(call =>
        {
            var found = Tab.TryGetValue(call.ArgAt<string>(0), out var value);
            call[1] = value;
            return found;
        });
        extensions.Add((ReadVariable)(name => Variables.GetValueOrDefault(name)));
        extensions.Add((ConnectReparo)((settings, robotKey) =>
        {
            Connections.Add((settings.BaseUrl, robotKey));
            return Reparo;
        }));
        extensions.Add(Orchestrator);
    }
}
