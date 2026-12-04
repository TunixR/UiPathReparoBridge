namespace Reparo.UiPathBridge.Core.Tests;

public class SettingsTests
{
    private readonly List<string> errors = new();

    [Theory]
    [InlineData("http://localhost:8000")]
    [InlineData("https://reparo.example/")]
    public void GoodSettingsLogNothing(string url)
    {
        ClientFrom(url, "key");

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null, "key", "REPARO_BASE_URL")]
    [InlineData("ftp://reparo.example", "key", "REPARO_BASE_URL")]
    [InlineData("reparo.example", "key", "REPARO_BASE_URL")]
    [InlineData("https://reparo.example", null, "REPARO_ROBOT_KEY")]
    [InlineData("https://reparo.example", " ", "REPARO_ROBOT_KEY")]
    public void ABadSettingIsNamedInOneErrorAndNothingGoesToReparo(string? url, string? key, string named)
    {
        var reparo = ClientFrom(url, key);

        Assert.Contains(named, Assert.Single(errors), StringComparison.Ordinal);
        Assert.Null(reparo);
    }

    private IRecoveryClient? ClientFrom(string? url, string? key)
    {
        var settings = new Dictionary<string, string?> { ["REPARO_BASE_URL"] = url, ["REPARO_ROBOT_KEY"] = key };
        return Settings.ClientFrom(settings.GetValueOrDefault, (level, message) => errors.Add($"{level} {message}"));
    }
}
