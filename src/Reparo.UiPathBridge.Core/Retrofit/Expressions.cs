using System.Xml.Linq;
using static Reparo.UiPathBridge.Core.XamlNames;

namespace Reparo.UiPathBridge.Core;

/// <summary>The expressions the retrofit writes, in the language of the author's workflow file.</summary>
internal sealed class Expressions
{
    private readonly XElement root;
    private readonly bool cSharp;

    public Expressions(XElement root)
    {
        this.root = root;
        cSharp = (string?)root.Attribute(ExpressionEditor) == "C#" || root.Descendants().Any(element => element.Name.Namespace == CSharp);
    }

    public string Unset => cSharp ? "default" : "Nothing";

    public static bool IsBracketed(string text) => text.StartsWith('[') && text.EndsWith(']');

    public VariableName Name(string name) => new(name, ignoreCase: !cSharp);

    public XElement In(string type, string expression) => Argument(InArgument, "CSharpValue", type, expression);

    public XElement Out(string type, string variable) => Argument(OutArgument, "CSharpReference", type, variable);

    public string ListOf(string itemType, string items)
    {
        var item = CodeOf(itemType);
        return $"System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast{(cSharp ? $"<{item}>" : $"(Of {item})")}({items}))";
    }

    /// <summary>The XAML name of a type, with a prefix the file declares for its namespace.</summary>
    public string TypeIn(string clrNamespace, string prefix, string type)
    {
        var declared = root.Attributes().FirstOrDefault(attribute => attribute.IsNamespaceDeclaration && attribute.Value.StartsWith($"clr-namespace:{clrNamespace};", StringComparison.Ordinal));
        if (declared is null)
        {
            declared = new XAttribute(XNamespace.Xmlns + FreePrefix(prefix), $"clr-namespace:{clrNamespace};assembly=System.Private.CoreLib");
            root.Add(declared);
        }

        return $"{declared.Name.LocalName}:{type}";
    }

    public string FreePrefix(string prefix) => root.GetNamespaceOfPrefix(prefix) is null ? prefix : FreePrefix(prefix + "1");

    private XElement Argument(XName argument, string cSharpExpression, string type, string expression) =>
        new(argument, new XAttribute(TypeArguments, type), cSharp
            ? new XElement(CSharp + cSharpExpression, new XAttribute(TypeArguments, type), expression)
            : $"[{expression}]");

    private string CodeOf(string xamlType)
    {
        var type = xamlType.Trim();
        if (type.EndsWith("[]", StringComparison.Ordinal))
        {
            return CodeOf(type[..^2]) + (cSharp ? "[]" : "()");
        }

        var open = type.IndexOf('(', StringComparison.Ordinal);
        if (open < 0)
        {
            return ClrNameOf(type);
        }

        var arguments = string.Join(", ", ArgumentsIn(type[(open + 1)..^1]).Select(CodeOf));
        return ClrNameOf(type[..open]) + (cSharp ? $"<{arguments}>" : $"(Of {arguments})");
    }

    private string ClrNameOf(string name)
    {
        const string Clr = "clr-namespace:";
        var colon = name.IndexOf(':', StringComparison.Ordinal);
        var type = name[(colon + 1)..];
        var uri = colon < 0 ? "" : root.GetNamespaceOfPrefix(name[..colon])?.NamespaceName ?? "";
        // UiPath's own namespaces don't say which one a type is in. Studio imports theirs into the file that uses them.
        return uri == Xaml.NamespaceName ? $"System.{type}"
            : uri.StartsWith(Clr, StringComparison.Ordinal) ? $"{uri[Clr.Length..].Split(';')[0]}.{type}"
            : type;
    }

    private static IEnumerable<string> ArgumentsIn(string list)
    {
        var (start, depth) = (0, 0);
        for (var at = 0; at < list.Length; at++)
        {
            depth += list[at] switch { '(' => 1, ')' => -1, _ => 0 };
            if (list[at] == ',' && depth == 0)
            {
                yield return list[start..at];
                start = at + 1;
            }
        }

        yield return list[start..];
    }
}
