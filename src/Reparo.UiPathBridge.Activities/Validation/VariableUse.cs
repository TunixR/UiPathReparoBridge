using System.Activities;
using System.Activities.Expressions;
using System.Collections;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal static class VariableUse
{
    /// <summary>Whether an expression in one of the activity's own properties, or in its target's selectors, names the Variable.</summary>
    public static bool Uses(this Activity activity, Variable variable)
    {
        var name = new VariableName(variable.Name);
        return ExpressionsOf(activity).Any(name.IsIn);
    }

    private static IEnumerable<string> ExpressionsOf(Activity activity) =>
        BlockTree.ValuesOf(activity)
            .SelectMany(value => value is IDictionary values ? values.Values.Cast<object?>() : new[] { value })
            .Concat(activity.GetType().GetProperty(nameof(IUiPathActivity.Target))?.GetValue(activity) is { } target ? BlockTree.ValuesOf(target) : Array.Empty<object?>())
            .Select(value => ((value as Argument)?.Expression as ITextExpression)?.ExpressionText)
            .OfType<string>();
}
