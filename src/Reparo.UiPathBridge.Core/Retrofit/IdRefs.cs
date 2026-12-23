using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using static Reparo.UiPathBridge.Core.XamlNames;

namespace Reparo.UiPathBridge.Core;

/// <summary>Numbers new activities as Studio does, after the highest number the file has for the type.</summary>
internal sealed class IdRefs
{
    private static readonly Regex Numbered = new(@"^(?<type>.+)_(?<number>\d{1,9})$", RegexOptions.Compiled);

    private readonly Dictionary<string, int> last = new();

    public IdRefs(XElement root)
    {
        var written = root.DescendantsAndSelf().SelectMany(element => new[] { (string?)element.Attribute(IdRef), (string?)element.Element(IdRef) }).OfType<string>();
        foreach (var id in written.Select(id => Numbered.Match(id)).Where(id => id.Success))
        {
            var type = id.Groups["type"].Value;
            last[type] = Math.Max(last.GetValueOrDefault(type), int.Parse(id.Groups["number"].Value, CultureInfo.InvariantCulture));
        }
    }

    public XElement New(XName type, string? name)
    {
        var number = last[type.LocalName] = last.GetValueOrDefault(type.LocalName) + 1;
        return new XElement(type, name is null ? null : new XAttribute(DisplayName, name), new XAttribute(IdRef, $"{type.LocalName}_{number}"));
    }
}
