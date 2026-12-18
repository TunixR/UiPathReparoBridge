using System.Net;

namespace Reparo.UiPathBridge.Core.Tests;

public class SettingsTests
{
    private const string Url = "https://reparo.example/";
    private readonly Dictionary<string, string?> variables = new() { ["REPARO_BASE_URL"] = Url, ["REPARO_ROBOT_KEY"] = "key" };
    private readonly Dictionary<string, string?> tab = new();
    private readonly List<string> errors = new();

    [Theory]
    [InlineData("http://localhost:8000")]
    [InlineData("https://reparo.example/")]
    public void GoodSettingsLogNothing(string url)
    {
        variables["REPARO_BASE_URL"] = url;

        Assert.NotNull(Read());
        Assert.Empty(errors);
    }

    [Fact]
    public void TheTabGivesWhatNoVariableSets()
    {
        variables.Remove("REPARO_BASE_URL");
        tab["Reparo.Connection.BaseUrl"] = "https://from-the-tab.example/";

        Assert.Equal(new Uri("https://from-the-tab.example/"), Read()!.BaseUrl);
    }

    [Fact]
    public void AVariableOverridesTheTab()
    {
        tab["Reparo.Connection.BaseUrl"] = "https://from-the-tab.example/";

        Assert.Equal(new Uri(Url), Read()!.BaseUrl);
    }

    [Fact]
    public void ABlankTabValueIsUnset()
    {
        tab["Reparo.Recovery.TypeMethod"] = "";

        Assert.Equal(TypeMethod.Keys, Read()!.TypeMethod);
    }

    [Theory]
    [InlineData(null, TypeMethod.Keys)]
    [InlineData("", TypeMethod.Keys)]
    [InlineData("keys", TypeMethod.Keys)]
    [InlineData("unicode", TypeMethod.Unicode)]
    [InlineData("paste", TypeMethod.Paste)]
    public void TextIsTypedWithKeysUnlessTheSettingSaysOtherwise(string? setting, TypeMethod typeMethod)
    {
        variables["REPARO_TYPE_METHOD"] = setting;

        Assert.Equal(typeMethod, Read()!.TypeMethod);
    }

    [Theory]
    [InlineData(null, ModelFormat.Xaml)]
    [InlineData("xaml", ModelFormat.Xaml)]
    [InlineData("bpmn", ModelFormat.Bpmn)]
    [InlineData("compact", ModelFormat.Compact)]
    public void TheProcessModelIsXamlUnlessTheSettingSaysOtherwise(string? setting, ModelFormat modelFormat)
    {
        variables["REPARO_MODEL_FORMAT"] = setting;

        Assert.Equal(modelFormat, Read()!.ModelFormat);
    }

    [Fact]
    public void ARecoveryHasThreeConnectAttemptsAndWaitsForSilenceAtMostTwoMinutesWithNoDeadline()
    {
        Assert.Equal(new RecoveryLimits(3, TimeSpan.FromSeconds(120), Deadline: null), Read()!.Limits);
    }

    [Fact]
    public void TheSettingsSetTheRecoveryLimits()
    {
        variables["REPARO_CONNECT_ATTEMPTS"] = "1";
        variables["REPARO_SILENCE_TIMEOUT"] = "30";
        variables["REPARO_RECOVERY_DEADLINE"] = "600";

        Assert.Equal(new RecoveryLimits(1, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(600)), Read()!.Limits);
    }

    [Fact]
    public void FailuresGoToAnEvalAgentOnlyWhenTheSettingNamesOne()
    {
        Assert.Null(Read()!.EvalAgentId);

        variables["REPARO_EVAL_AGENT_ID"] = "8c0e5a7d-3b1f-4d2a-9e6c-5f4b3a2d1c0e";

        Assert.Equal(new Guid(0x8c0e5a7d, 0x3b1f, 0x4d2a, 0x9e, 0x6c, 0x5f, 0x4b, 0x3a, 0x2d, 0x1c, 0x0e), Read()!.EvalAgentId);
    }

    [Fact]
    public void TheRobotKeyComesFromTheVariableWhenNoAssetIsNamed()
    {
        var key = Assert.IsType<RobotKeyFromVariable>(Read()!.RobotKey).Key;

        Assert.Equal("key", new NetworkCredential("", key).Password);
    }

    [Fact]
    public void ANamedAssetGivesTheRobotKey()
    {
        variables["REPARO_ROBOT_KEY_ASSET"] = "ReparoKey";
        tab["Reparo.RobotKey.AssetFolder"] = "Shared/Finance";

        Assert.Equal(new RobotKeyAsset("ReparoKey", "Shared/Finance"), Read()!.RobotKey);
    }

    [Fact]
    public void AnAssetWithNoFolderIsReadFromTheJobsFolder()
    {
        tab["Reparo.RobotKey.Asset"] = "ReparoKey";
        variables.Remove("REPARO_ROBOT_KEY");

        Assert.Equal(new RobotKeyAsset("ReparoKey", Folder: null), Read()!.RobotKey);
    }

    [Theory]
    [InlineData("REPARO_BASE_URL", null, "set REPARO_BASE_URL or the Reparo tab's Base URL")]
    [InlineData("REPARO_BASE_URL", "ftp://reparo.example", "REPARO_BASE_URL must be")]
    [InlineData("REPARO_BASE_URL", "reparo.example", "REPARO_BASE_URL must be")]
    [InlineData("REPARO_ROBOT_KEY", null, "REPARO_ROBOT_KEY")]
    [InlineData("REPARO_ROBOT_KEY", " ", "REPARO_ROBOT_KEY")]
    [InlineData("REPARO_ROBOT_KEY_ASSET", " ReparoKey", "REPARO_ROBOT_KEY_ASSET must be")]
    [InlineData("REPARO_TYPE_METHOD", "Paste", "REPARO_TYPE_METHOD must be")]
    [InlineData("REPARO_MODEL_FORMAT", "XAML", "REPARO_MODEL_FORMAT must be")]
    [InlineData("REPARO_CONNECT_ATTEMPTS", "0", "REPARO_CONNECT_ATTEMPTS must be")]
    [InlineData("REPARO_CONNECT_ATTEMPTS", "three", "REPARO_CONNECT_ATTEMPTS must be")]
    [InlineData("REPARO_SILENCE_TIMEOUT", "0", "REPARO_SILENCE_TIMEOUT must be")]
    [InlineData("REPARO_SILENCE_TIMEOUT", "1.5", "REPARO_SILENCE_TIMEOUT must be")]
    [InlineData("REPARO_RECOVERY_DEADLINE", "-600", "REPARO_RECOVERY_DEADLINE must be")]
    [InlineData("REPARO_EVAL_AGENT_ID", "agent-7", "REPARO_EVAL_AGENT_ID must be")]
    public void ABadSettingIsNamedInOneErrorAndNothingGoesToReparo(string name, string? value, string error)
    {
        variables[name] = value;

        var settings = Read();

        Assert.Contains(error, Assert.Single(errors), StringComparison.Ordinal);
        Assert.Null(settings);
    }

    [Fact]
    public void AMalformedAssetNameIsTheOnlyErrorEvenWithNoRobotKeyVariable()
    {
        variables.Remove("REPARO_ROBOT_KEY");
        variables["REPARO_ROBOT_KEY_ASSET"] = " ReparoKey";

        Assert.Null(Read());
        Assert.Contains("REPARO_ROBOT_KEY_ASSET must be", Assert.Single(errors), StringComparison.Ordinal);
    }

    [Fact]
    public void ABadValueInTheTabIsNamedByItsLabel()
    {
        tab["Reparo.Connection.ConnectAttempts"] = "0";

        Assert.Null(Read());
        Assert.Contains("the Reparo tab's Connect attempts must be", Assert.Single(errors), StringComparison.Ordinal);
    }

    [Fact]
    public void AnErrorNeverShowsTheValueItRejects()
    {
        variables["REPARO_BASE_URL"] = "ftp://user:secret@reparo.example";
        variables["REPARO_ROBOT_KEY"] = " ";
        variables["REPARO_TYPE_METHOD"] = "secret-method";
        tab["Reparo.Recovery.ModelFormat"] = "secret-format";
        tab["Reparo.Connection.RecoveryDeadlineSeconds"] = "secret";

        Read();

        Assert.Equal(5, errors.Count);
        Assert.DoesNotContain(errors, error => error.Contains("secret", StringComparison.Ordinal));
    }

    private Settings? Read() =>
        Settings.Read(variables.GetValueOrDefault, tab.GetValueOrDefault, (level, message) => errors.Add($"{level} {message}"));
}
