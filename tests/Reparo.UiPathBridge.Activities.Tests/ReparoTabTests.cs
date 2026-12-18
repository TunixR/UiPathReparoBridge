using NSubstitute;
using UiPath.Studio.Activities.Api;
using UiPath.Studio.Activities.Api.Settings;

namespace Reparo.UiPathBridge.Activities.Tests;

public class ReparoTabTests
{
    private readonly Dictionary<string, SettingDescriptionBase> shown = new();

    public ReparoTabTests()
    {
        var studio = Substitute.For<IWorkflowDesignApi>();
        studio.HasFeature(DesignFeatureKeys.Settings).Returns(true);
        studio.Settings.When(tab => tab.AddSetting(Arg.Any<SettingsEditorControlContainer>(), Arg.Any<SettingDescriptionBase>()))
            .Do(call => shown.Add(call.ArgAt<SettingDescriptionBase>(1).Key, call.ArgAt<SettingDescriptionBase>(1)));
        new ReparoTab().Initialize(studio);
    }

    [Fact]
    public void TheTabHoldsEverySettingButTheRobotKey()
    {
        Assert.Equal(
            new[]
            {
                "Reparo.Connection.BaseUrl", "Reparo.Connection.ConnectAttempts", "Reparo.Connection.SilenceTimeoutSeconds",
                "Reparo.Connection.RecoveryDeadlineSeconds", "Reparo.Connection.EvalAgentId", "Reparo.RobotKey.Asset", "Reparo.RobotKey.AssetFolder",
                "Reparo.Recovery.ModelFormat", "Reparo.Recovery.TypeMethod",
            },
            shown.Keys);
    }

    [Theory]
    [InlineData("Reparo.Connection.BaseUrl", "https://reparo.example", true)]
    [InlineData("Reparo.Connection.BaseUrl", "", false)]
    [InlineData("Reparo.Connection.RecoveryDeadlineSeconds", "", true)]
    public void ATextValueIsRejectedAsItIsTyped(string key, string typed, bool accepted)
    {
        var problem = ((SingleValueEditorDescription<string>)shown[key]).Validate(typed);

        Assert.Equal(accepted, problem is null);
    }

    [Theory]
    [InlineData("Reparo.Connection.ConnectAttempts", 1, true)]
    [InlineData("Reparo.Connection.ConnectAttempts", 0, false)]
    public void ANumberIsRejectedAsItIsTyped(string key, int typed, bool accepted)
    {
        var number = (SingleValueEditorDescription<int>)shown[key];

        Assert.Equal(accepted, number.Validate(typed) is null);
    }

    [Theory]
    [InlineData("Reparo.Recovery.ModelFormat", "xaml", "xaml", "bpmn", "compact")]
    [InlineData("Reparo.Recovery.TypeMethod", "keys", "keys", "unicode", "paste")]
    public void AChoiceListShowsItsValuesAndStartsAtTheDefault(string key, string start, params string[] values)
    {
        var choice = (SingleValueSelectorDescription)shown[key];

        Assert.Equal(values, choice.Values);
        Assert.Equal(start, choice.DefaultValue);
        Assert.Equal(values, choice.Values.Select(choice.GetDisplayValue));
    }
}
