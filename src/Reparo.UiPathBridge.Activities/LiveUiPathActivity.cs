using System.Activities;
using System.Activities.Expressions;
using System.Collections;
using System.Data;
using System.Globalization;
using System.Reflection;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

// A UiPath activity in a run, with the arguments Workflow tracked for it. An input is the value it ran with, and a
// selector is the text the author wrote: an expression in one may hold what the UI log must not.
internal sealed class LiveUiPathActivity : IUiPathActivity
{
    private const string ModernTargetType = "UiPath.UIAutomationNext.Target";
    private const string ClassicTargetType = "UiPath.Core.Activities.Target";
    private const string ElementOutput = "OutUiElement";

    private readonly Activity activity;
    private readonly IDictionary<string, object> arguments;

    public LiveUiPathActivity(Activity activity, IDictionary<string, object> arguments)
    {
        this.activity = activity;
        this.arguments = arguments;
    }

    public string TypeName => activity.GetType().Name.Split('`')[0];

    public UiTarget? Target
    {
        get
        {
            var target = activity.GetType().GetProperty(nameof(Target))?.GetValue(activity);
            var types = TypesOf(target).Select(type => type.FullName).ToList();
            return target switch
            {
                null => null,
                _ when types.Contains(ModernTargetType) => new ModernTarget(WrittenIn(target, "FriendlyName"), WrittenIn(target, "Text"), ModernSelectorOf(target)),
                _ when types.Contains(ClassicTargetType) => new ClassicTarget(WrittenIn(target, "Selector")),
                _ => null,
            };
        }
    }

    public bool HasOutput => Outputs.Any();

    private IEnumerable<PropertyInfo> Outputs =>
        activity.GetType().GetProperties().Where(property =>
            property.Name != ElementOutput
            && (typeof(OutArgument).IsAssignableFrom(property.PropertyType) || typeof(InOutArgument).IsAssignableFrom(property.PropertyType)));

    public string? TextOf(string name) => Tracked(name) ?? WrittenIn(activity, name);

    public bool IsSet(string name) =>
        (arguments.TryGetValue(name, out var tracked) && tracked is not null)
        || activity.GetType().GetProperty(name)?.GetValue(activity) is not (null or Argument { Expression: null });

    public string? Output() => Outputs.Select(output => Tracked(output.Name)).FirstOrDefault(text => text is not null);

    // UiPath keeps a Modern element's selector in two arguments: its window's, and the element's below the window.
    private static string ModernSelectorOf(object target) => WrittenIn(target, "ScopeSelectorArgument") + WrittenIn(target, "FullSelectorArgument");

    private static string? WrittenIn(object owner, string name) => owner.GetType().GetProperty(name)?.GetValue(owner) switch
    {
        Argument { Expression: ITextExpression expression } => expression.ExpressionText,
        Argument { Expression: { } expression } when expression.GetType() is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(Literal<>) =>
            AsText(type.GetProperty(nameof(Literal<object>.Value))!.GetValue(expression)),
        Argument => null,
        var value => AsText(value),
    };

    // Only what reads as text. Anything else would give its type's name, and a secure string must never be read.
    private static string? AsText(object? value) => value switch
    {
        string text => text,
        DataTable table => string.Join('\n', table.Rows.Cast<DataRow>().Select(row => CsvLine(row.ItemArray)).Prepend(CsvLine(table.Columns.Cast<DataColumn>().Select(column => column.ColumnName)))),
        IEnumerable values => string.Join(", ", values.Cast<object?>().Select(AsText).Where(text => text is not null)),
        IConvertible plain => plain.ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    private static string CsvLine(IEnumerable<object?> cells) =>
        string.Join(',', cells.Select(AsText).Select(cell => cell is not null && cell.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? $"\"{cell.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : cell));

    private static IEnumerable<Type> TypesOf(object? value)
    {
        for (var type = value?.GetType(); type is not null; type = type.BaseType)
        {
            yield return type;
        }
    }

    private string? Tracked(string name) => arguments.TryGetValue(name, out var value) ? AsText(value) : null;
}
