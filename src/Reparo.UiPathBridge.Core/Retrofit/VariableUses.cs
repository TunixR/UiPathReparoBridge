using System.Xml.Linq;
using static Reparo.UiPathBridge.Core.XamlNames;

namespace Reparo.UiPathBridge.Core;

/// <summary>Where a workflow file uses a variable: in its expressions, and as {{name}} in its selectors.</summary>
internal sealed class VariableUses
{
    private readonly Expressions expressions;

    public VariableUses(Expressions expressions) => this.expressions = expressions;

    /// <summary>The elements that use it themselves, leaving out each scope that declares another variable of its name.</summary>
    public IEnumerable<XElement> In(XElement scope, string name)
    {
        var use = expressions.Name(name);
        return Seen(scope).Where(element =>
            AttributesOf(element).Any(attribute => IsIn(attribute.Value, IsExpression(attribute)))
            || element.Nodes().OfType<XText>().Any(text => IsIn(text.Value, IsExpression(text))));

        IEnumerable<XElement> Seen(XElement element) => element.Elements().Where(child => !Declares(child, name)).SelectMany(Seen).Prepend(element);

        bool IsIn(string written, bool isExpression) => isExpression ? use.IsIn(written) : written.Contains(InSelector(name), StringComparison.OrdinalIgnoreCase);
    }

    public void Rename(XElement scope, string name, string to)
    {
        var use = expressions.Name(name);
        foreach (var element in In(scope, name).ToList())
        {
            foreach (var attribute in AttributesOf(element))
            {
                attribute.Value = Renamed(attribute.Value, IsExpression(attribute));
            }

            foreach (var text in element.Nodes().OfType<XText>())
            {
                text.Value = Renamed(text.Value, IsExpression(text));
            }
        }

        string Renamed(string written, bool isExpression) =>
            isExpression ? use.Renamed(written, to) : written.Replace(InSelector(name), InSelector(to), StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<XAttribute> AttributesOf(XElement element) =>
        element.Attributes().Where(attribute => attribute.Name.NamespaceName.Length == 0 && attribute.Name != DisplayName);

    private static bool IsExpression(XAttribute attribute) => attribute.Name == "ExpressionText" || Expressions.IsBracketed(attribute.Value);

    private static bool IsExpression(XText text) => text.Parent!.Name.Namespace == CSharp || Expressions.IsBracketed(text.Value.Trim());

    private static string InSelector(string name) => "{{" + name + "}}";

    private static bool Declares(XElement scope, string name) =>
        (scope.Property(Variables)?.Elements() ?? scope.Elements().Where(property => property.Name.LocalName.EndsWith(".Argument", StringComparison.Ordinal)).Elements())
        .Any(declared => string.Equals((string?)declared.Attribute("Name"), name, StringComparison.OrdinalIgnoreCase));
}
