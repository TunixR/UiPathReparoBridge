using System.Activities;
using System.Activities.Expressions;
using System.Collections;
using Reparo.UiPathBridge.Core;
using System.Text.RegularExpressions;

namespace Reparo.UiPathBridge.Activities;

internal static class VariableUse
{
    private static readonly Regex Text = new(@"(?<!\$)""(?:[^""]|"""")*""", RegexOptions.Compiled);

    /// <summary>Whether an expression in one of the activity's own properties, or in its target's selectors, names the Variable.</summary>
    public static bool Uses(this Activity activity, Variable variable)
    {
        // VB ignores the case of a name.
        var name = new Regex($@"(?<![\w.]){Regex.Escape(variable.Name)}(?!\w)", RegexOptions.IgnoreCase);
        return ExpressionsOf(activity).Any(expression => name.IsMatch(Text.Replace(expression, "")));
    }

    private static IEnumerable<string> ExpressionsOf(Activity activity) =>
        BlockTree.ValuesOf(activity)
            .SelectMany(value => value is IDictionary values ? values.Values.Cast<object?>() : new[] { value })
            .Concat(activity.GetType().GetProperty(nameof(IUiPathActivity.Target))?.GetValue(activity) is { } target ? BlockTree.ValuesOf(target) : Array.Empty<object?>())
            .Select(value => ((value as Argument)?.Expression as ITextExpression)?.ExpressionText)
            .OfType<string>();
}
