namespace Reparo.UiPathBridge.Core.Tests;

internal sealed record FakeUiPathActivity(string TypeName, UiTarget? Target = null, bool HasOutput = false) : IUiPathActivity
{
    public Dictionary<string, string> Properties { get; init; } = new();

    public bool? FoundItsElement => null;

    public static FakeUiPathActivity Modern(string typeName, string? friendlyName = null, string? selector = null, bool hasOutput = false) =>
        new(typeName, new ModernTarget(friendlyName, Text: null, selector), hasOutput);

    public static FakeUiPathActivity Classic(string typeName, string? selector = null, bool hasOutput = false) =>
        new(typeName, new ClassicTarget(selector), hasOutput);

    public string? TextOf(string name) => Properties.GetValueOrDefault(name);

    public bool IsSet(string name) => Properties.ContainsKey(name);
}
