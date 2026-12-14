namespace Reparo.UiPathBridge.Core.Tests;

public class SettingsTests
{
    private const string Url = "https://reparo.example/";
    private readonly List<string> errors = new();

    [Theory]
    [InlineData("http://localhost:8000")]
    [InlineData("https://reparo.example/")]
    public void GoodSettingsLogNothing(string url)
    {
        Assert.NotNull(Read(url, "key"));

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null, TypeMethod.Keys)]
    [InlineData("", TypeMethod.Keys)]
    [InlineData("keys", TypeMethod.Keys)]
    [InlineData("unicode", TypeMethod.Unicode)]
    [InlineData("paste", TypeMethod.Paste)]
    public void TextIsTypedWithKeysUnlessTheSettingSaysOtherwise(string? setting, TypeMethod typeMethod)
    {
        Assert.Equal(typeMethod, Read(Url, "key", setting)!.TypeMethod);
    }

    [Theory]
    [InlineData(null, ModelFormat.Xaml)]
    [InlineData("", ModelFormat.Xaml)]
    [InlineData("xaml", ModelFormat.Xaml)]
    [InlineData("bpmn", ModelFormat.Bpmn)]
    [InlineData("compact", ModelFormat.Compact)]
    public void TheProcessModelIsXamlUnlessTheSettingSaysOtherwise(string? setting, ModelFormat modelFormat)
    {
        Assert.Equal(modelFormat, Read(Url, "key", modelFormat: setting)!.ModelFormat);
    }

    [Theory]
    [InlineData(null, "key", null, null, "REPARO_BASE_URL")]
    [InlineData("ftp://reparo.example", "key", null, null, "REPARO_BASE_URL")]
    [InlineData("reparo.example", "key", null, null, "REPARO_BASE_URL")]
    [InlineData(Url, null, null, null, "REPARO_ROBOT_KEY")]
    [InlineData(Url, " ", null, null, "REPARO_ROBOT_KEY")]
    [InlineData(Url, "key", "Paste", null, "REPARO_TYPE_METHOD")]
    [InlineData(Url, "key", "clipboard", null, "REPARO_TYPE_METHOD")]
    [InlineData(Url, "key", null, "XAML", "REPARO_MODEL_FORMAT")]
    [InlineData(Url, "key", null, "json", "REPARO_MODEL_FORMAT")]
    public void ABadSettingIsNamedInOneErrorAndNothingGoesToReparo(string? url, string? key, string? typeMethod, string? modelFormat, string named)
    {
        var settings = Read(url, key, typeMethod, modelFormat);

        Assert.Contains(named, Assert.Single(errors), StringComparison.Ordinal);
        Assert.Null(settings);
    }

    [Fact]
    public void AnErrorNeverShowsTheValueItRejects()
    {
        Read("ftp://user:secret@reparo.example", " ", "secret-method", "secret-format");

        Assert.Equal(4, errors.Count);
        Assert.DoesNotContain(errors, error => error.Contains("secret", StringComparison.Ordinal));
    }

    private Settings? Read(string? url, string? key, string? typeMethod = null, string? modelFormat = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["REPARO_BASE_URL"] = url,
            ["REPARO_ROBOT_KEY"] = key,
            ["REPARO_TYPE_METHOD"] = typeMethod,
            ["REPARO_MODEL_FORMAT"] = modelFormat,
        };
        return Settings.Read(settings.GetValueOrDefault, (level, message) => errors.Add($"{level} {message}"));
    }
}
