using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

// Masks every text but these, so that a property a later UiPath adds is masked until someone decides it isn't a value.
internal static class XamlMask
{
    public const string IdRef = "WorkflowViewState.IdRef";

    private static readonly HashSet<string> Kept = new() { "DisplayName", "TypeArguments", "Annotation.AnnotationText", IdRef };
    private static readonly HashSet<string> KeepTheirName = new() { "Variable", "DelegateInArgument", "DelegateOutArgument" };

    /// <summary>Writes *** over every value in <paramref name="element"/>. Its names, ids, types, annotations and UI targets stay.</summary>
    public static void Values(XElement element)
    {
        var targets = element.DescendantsAndSelf().Select(activity => new XamlUiPathActivity(activity).TargetElement).OfType<XElement>().ToHashSet();
        Mask(element, targets);
    }

    private static void Mask(XElement element, HashSet<XElement> targets)
    {
        if (targets.Contains(element) || Kept.Any(name => element.Name.LocalName == name || element.Name.LocalName.EndsWith($".{name}", StringComparison.Ordinal)))
        {
            return;
        }

        foreach (var attribute in element.Attributes().Where(attribute => !IsKept(attribute)))
        {
            attribute.Value = UiPathActivities.Masked;
        }

        foreach (var text in element.Nodes().OfType<XText>())
        {
            text.Value = UiPathActivities.Masked;
        }

        foreach (var child in element.Elements())
        {
            Mask(child, targets);
        }
    }

    private static bool IsKept(XAttribute attribute) =>
        attribute.IsNamespaceDeclaration
        || attribute.Name.Namespace == XNamespace.Xml
        || attribute.Value == XamlUiPathActivity.Null
        || Kept.Contains(attribute.Name.LocalName)
        || (attribute.Name.LocalName == "Name" && KeepTheirName.Contains(attribute.Parent!.Name.LocalName));
}
