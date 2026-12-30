using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

internal sealed class SavedReads
{
    private static readonly Regex Name = new(@"^[\p{L}_]\w*$", RegexOptions.Compiled);

    private readonly VariableUses uses;
    private readonly IReadOnlySet<string> arguments;

    public SavedReads(VariableUses uses, IReadOnlySet<string> arguments) => (this.uses, this.arguments) = (uses, arguments);

    /// <summary>Whether <paramref name="next"/> is an Assign of the author's that puts what <paramref name="activity"/> read in variables.</summary>
    public bool IsSavedBy(XElement activity, XElement next)
    {
        var assigns = AssignsOf(next).ToList();
        return next.Parent == activity.Parent
            && !next.IsMadeUp()
            && assigns.All(assign => IsAVariable(assign.TextOf("To")))
            && ReadBy(activity).Any(value => assigns.Any(assign => uses.In(WithoutTo(assign), value).Any()));
    }

    private static IEnumerable<XElement> AssignsOf(XElement activity) => activity.TypeName() switch
    {
        "Assign" => new[] { activity },
        "MultipleAssign" => activity.Descendants().Where(element => element.TypeName() == "AssignOperation"),
        _ => Enumerable.Empty<XElement>(),
    };

    // Reparo can give a Variable its value when it continues the run after the read. It never gets an argument, or a part of an object.
    private bool IsAVariable(string? to) => to is not null && Name.IsMatch(to.Trim()) && !arguments.Contains(to.Trim());

    private static IEnumerable<string> ReadBy(XElement activity)
    {
        var onTheUi = activity.WithAllSteps().Where(WrittenXaml.IsUi).ToList();
        return onTheUi.Exists(step => step.Kind() == UiPathActivityKind.Action)
            ? Enumerable.Empty<string>()
            : onTheUi.SelectMany(step => UiPathActivities.OutputsOf(step.TypeName()).Select(step.TextOf)).OfType<string>();
    }

    private static XElement WithoutTo(XElement assign)
    {
        var value = new XElement(assign);
        value.Attribute("To")?.Remove();
        value.Property("To")?.Remove();
        return value;
    }
}
