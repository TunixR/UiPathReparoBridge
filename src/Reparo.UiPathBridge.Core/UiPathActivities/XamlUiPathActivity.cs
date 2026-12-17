using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

public sealed class XamlUiPathActivity : IUiPathActivity
{
    private const string Modern = "http://schemas.uipath.com/workflow/activities/uix";
    private const string Classic = "http://schemas.uipath.com/workflow/activities";
    internal const string Null = "{x:Null}";
    private const string EscapedBrace = "{}";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private readonly XElement activity;

    public XamlUiPathActivity(XElement activity) => this.activity = activity;

    public string TypeName => activity.Name.LocalName;

    public UiTarget? Target => TargetElement switch
    {
        null => null,
        { Name.NamespaceName: Modern } target => new ModernTarget(
            Written(target, "FriendlyName"), Written(target, "Text"), ArgumentIn(target, "ScopeSelectorArgument") + ArgumentIn(target, "FullSelectorArgument")),
        var target => new ClassicTarget(ArgumentIn(target, "Selector")),
    };

    // A workflow file can't say: it leaves out an Out argument the author didn't set, and writes the others as In arguments.
    public bool HasOutput => false;

    public bool? FoundItsElement => null;

    internal XElement? TargetElement =>
        PropertyElement(activity, nameof(Target))?.Elements().FirstOrDefault(target => target.Name.NamespaceName == Modern || target.Name == XName.Get("Target", Classic));

    public string? TextOf(string name) => ArgumentIn(activity, name);

    public bool IsSet(string name) => TextOf(name) is not null;

    private static string? ArgumentIn(XElement owner, string name)
    {
        if (Written(owner, name) is { } written)
        {
            return WithoutBrackets(written);
        }

        var argument = PropertyElement(owner, name)?.Elements().FirstOrDefault();
        if (argument is null || argument.Name == Xaml + "Null")
        {
            return null;
        }

        return argument.Elements().FirstOrDefault() is { } expression
            ? (string?)expression.Attribute("ExpressionText") ?? (string?)expression.Attribute("Value") ?? expression.Value
            : argument.Value is { Length: > 0 } text ? WithoutBrackets(text) : null;
    }

    private static string? Written(XElement owner, string name) => (string?)owner.Attribute(name) switch
    {
        null or Null => null,
        var text when text.StartsWith(EscapedBrace, StringComparison.Ordinal) => text[EscapedBrace.Length..],
        var text => text,
    };

    private static XElement? PropertyElement(XElement owner, string name) =>
        owner.Elements().FirstOrDefault(element => element.Name.LocalName == $"{owner.Name.LocalName}.{name}");

    private static string WithoutBrackets(string text) => text.StartsWith('[') && text.EndsWith(']') ? text[1..^1] : text;
}
