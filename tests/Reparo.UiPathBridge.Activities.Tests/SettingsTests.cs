using System.Net;
using NSubstitute;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class SettingsTests
{
    private readonly ProjectSettings settings = new();
    private readonly NodeNotFoundException failure = new();
    private readonly List<string> logged = new();
    private readonly List<string> performed = new();
    private readonly ReparoProcess process;

    public SettingsTests()
    {
        settings.Variables["REPARO_ROBOT_KEY"] = "variable-key";
        settings.Tab["Reparo.Connection.BaseUrl"] = "https://reparo.example/";
        process = new ReparoProcess
        {
            Body =
            {
                new ReparoActivity
                {
                    Body =
                    {
                        new ReparoTask { Body = new Do(() => performed.Add("open")) },
                        new ReparoTask { Body = new Do(() => throw failure) },
                    },
                },
            },
        };
    }

    [Fact]
    public void TheRobotKeyVariableIsTheRobotKeyWhenNoAssetIsNamed()
    {
        Record.Exception(RunProcess);

        var (baseUrl, robotKey) = Assert.Single(settings.Connections);
        Assert.Equal(new Uri("https://reparo.example/"), baseUrl);
        Assert.Equal("variable-key", new NetworkCredential(string.Empty, robotKey).Password);
    }

    [Fact]
    public void ANamedCredentialAssetIsTheRobotKey()
    {
        settings.Tab["Reparo.RobotKey.Asset"] = "ReparoKey";
        settings.Tab["Reparo.RobotKey.AssetFolder"] = "Shared/Finance";
        settings.Orchestrator.Holds("ReparoKey", "Shared/Finance", "asset-key");

        Record.Exception(RunProcess);

        var (baseUrl, robotKey) = Assert.Single(settings.Connections);
        Assert.Equal(new Uri("https://reparo.example/"), baseUrl);
        Assert.Equal("asset-key", new NetworkCredential(string.Empty, robotKey).Password);
        Assert.DoesNotContain(logged, line => line.Contains("asset-key", StringComparison.Ordinal));
        settings.Reparo.ReceivedWithAnyArgs(1).RecoverAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public void AnAssetThatCantBeReadRunsTheBlocksAsPlainContainersWithoutTryingTheVariable()
    {
        settings.Variables["REPARO_ROBOT_KEY_ASSET"] = "Missing";
        var completes = new ReparoProcess
        {
            Body = { new ReparoActivity { Body = { new ReparoTask { Body = new Do(() => performed.Add("open")) } } } },
        };

        CompiledWorkflow.Run(completes, logged: logged, settings: settings);

        Assert.Equal(new[] { "open" }, performed);
        Assert.Empty(settings.Connections);
        Assert.Contains("Credential asset", Assert.Single(logged, line => line.Contains("No failure will go to Reparo", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Fact]
    public void ABadSettingRunsTheBlocksAsPlainContainers()
    {
        settings.Tab["Reparo.Connection.BaseUrl"] = "reparo.example";

        Assert.Same(failure, Assert.Throws<NodeNotFoundException>(RunProcess));

        Assert.Equal(new[] { "open" }, performed);
        Assert.Empty(settings.Connections);
    }

    private void RunProcess() => CompiledWorkflow.Run(process, logged: logged, settings: settings);
}
