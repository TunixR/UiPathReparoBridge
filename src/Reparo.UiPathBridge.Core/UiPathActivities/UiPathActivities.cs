using System.Net;
using System.Text.RegularExpressions;

namespace Reparo.UiPathBridge.Core;

public static class UiPathActivities
{
    public const string Masked = "***";
    public const string InvokeWorkflowFile = "InvokeWorkflowFile";
    public const string WorkflowFileName = "WorkflowFileName";
    private const int FieldLimit = 200;

    // A check missing from here is logged as a read or an action, so Reparo sees it rather than loses it.
    private static readonly HashSet<string> Checks = new()
    {
        "UiElementExists", "NCheckElement", "NCheckState", "WaitUiElementAppear", "WaitUiElementVanish", "TextExists",
    };

    // A scope missing from here counts as a step with a body: a Process may put it around Activities, and no Task may hold it.
    private static readonly Dictionary<string, UiPathActivityRole> Roles = new[]
    {
        (UiPathActivityRole.Comment, "Comment CommentOut"),
        (UiPathActivityRole.Jump, "Break Continue"),
        (UiPathActivityRole.Invoke, InvokeWorkflowFile),
        (UiPathActivityRole.Card, "NApplicationCard NElementScope NSAPLogon OpenApplication OpenBrowser BrowserScope WindowScope ElementScope GetActiveWindow UseForegroundScope CVScope"),
        (UiPathActivityRole.ControlFlow, "If IfElseIf IfElseIfV2 Switch Parallel Pick Flowchart StateMachine TriggerScope MonitorEvents OnUiElementAppear OnUiElementVanish OnImageAppear OnImageVanish"),
        (UiPathActivityRole.Loop, "While DoWhile InterruptibleWhile InterruptibleDoWhile RepeatNumberOfTimesX"),
        (UiPathActivityRole.Wrapper, "Sequence SequenceX TryCatch RetryScope"),
        // UiPath keeps the parts of these in activities of their own.
        (UiPathActivityRole.Wrapper, "MultipleAssign AnchorBase AnchorContextAware VerifyControlAttribute AddTestDataQueueItem ModifyDate ModifyText SortX ExecuteMacroX InvokeVBAX UpdateChartX CreatePivotTableX CreatePivotTableXv2 FormatSlideContent RunMacro"),
    }.SelectMany(row => row.Item2.Split(' ').Select(type => (Type: type, Role: row.Item1))).ToDictionary(row => row.Type, row => row.Role);

    // XAML writes an output as it writes an input. A read missing from here counts as an action in a workflow file, so a
    // retrofit doesn't keep the Assign that saves it with it.
    private static readonly Dictionary<string, string[]> Outputs = new[]
    {
        ("NGetText GetFullText GetVisibleText GetOCRText", "TextString Text WordsInfo"),
        ("NGetAttribute NGetAttributeGeneric NGetClipboard GetAttribute CVGetText", "Result"),
        ("NExtractData NExtractDataGeneric ExtractData", "DataTable ExtractedData"),
        ("NExtractFormDataGeneric", "FormData"),
        ("NGetUrl", "CurrentUrl"),
        ("NGetBrowserData", "SessionData"),
        ("NSAPReadStatusbar ReadStatusbar", "MessageType MessageText MessageId MessageNumber MessageData"),
        ("NFindElements FindChildren", "Children"),
        ("FindImageMatches", "Matches"),
        ("FindRelative", "RelativeElement"),
        ("GetAncestor", "Ancestor"),
        ("WaitImageAppear", "FoundElement"),
        ("NSaveImage", "OutFile"),
        ("NTakeScreenshot TakeScreenshot", "SavedTo OutImage OutFile Screenshot"),
        ("GetValue", "Value"),
        ("GetPosition", "Rectangle"),
        ("ExportUiTree", "ExportedString"),
    }.SelectMany(row => row.Item1.Split(' ').Select(type => (Type: type, Outputs: row.Item2.Split(' ')))).ToDictionary(row => row.Type, row => row.Outputs);

    private static readonly Func<IUiPathActivity, string?>[] Inputs =
    {
        activity => activity.TextOf("Text"),
        activity => activity.TextOf("Shortcuts"),
        activity => activity.TextOf("Key") is { } key ? WithModifiers(activity.TextOf("KeyModifiers"), key) : null,
        activity => activity.TextOf("Item"),
        activity => activity.TextOf("Items"),
        activity => activity.TextOf("MultipleItems"),
        activity => activity.TextOf(WorkflowFileName),
        activity => activity.TextOf("Url"),
        activity => activity.TextOf("SingleFilePath"),
        activity => activity.TextOf("MultiFilePaths"),
        activity => activity.TextOf("Action"),
        activity => activity.TextOf("Direction") is { } direction ? Joined(direction, activity.TextOf("MovementUnits")) : null,
        activity => Joined(Unless(activity.TextOf("ClickType"), "Single", "CLICK_SINGLE"), Unless(activity.TextOf("MouseButton"), "Left", "BTN_LEFT")),
    };

    private static readonly string[] SecureInputs = { "SecureText", "SecurePassword" };
    private static readonly string[] TypedInputs = { "Text", "Shortcuts", "Key" };
    private static readonly string[] Names = { "aaname", "name", "title" };
    private static readonly Regex Node = new(@"<\w+(?<attributes>[^<>]*?)/?>", RegexOptions.Compiled);
    private static readonly Regex Attribute = new(@"(?<name>[\w:-]+)\s*=\s*'(?<value>[^']*)'", RegexOptions.Compiled);
    private static readonly Regex WordStart = new(@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.Compiled);

    public static UiPathActivityKind KindOf(IUiPathActivity activity) => activity switch
    {
        { Target: null } => UiPathActivityKind.NotUi,
        _ when Checks.Contains(activity.TypeName) => UiPathActivityKind.Check,
        { HasOutput: true } => UiPathActivityKind.Read,
        _ => UiPathActivityKind.Action,
    };

    public static UiPathActivityRole RoleOf(IUiPathActivity activity) =>
        Roles.TryGetValue(activity.TypeName, out var role) ? role
        : activity.TypeName.Contains("ForEach", StringComparison.Ordinal) ? UiPathActivityRole.Loop
        : UiPathActivityRole.Step;

    public static IReadOnlyList<string> OutputsOf(string typeName) => Outputs.GetValueOrDefault(typeName) ?? Array.Empty<string>();

    // UiPath closes a UiPath activity that ContinueOnError kept from failing as if it had succeeded. Only one that found
    // its element surely didn't fail.
    public static bool MayHaveFailed(IUiPathActivity activity) => activity.TextOf("ContinueOnError") == bool.TrueString && activity.FoundItsElement != true;

    // Unlike a Modern UiPath activity, a Classic one never says whether it found its element.
    public static bool NeverTellsItsFailure(IUiPathActivity activity) =>
        activity.Target is ClassicTarget && KindOf(activity) != UiPathActivityKind.Check && MayHaveFailed(activity);

    public static string ActionTypeOf(IUiPathActivity activity)
    {
        var name = activity.TypeName;
        var modern = name.Length > 1 && name[0] == 'N' && char.IsUpper(name[1]);
        return WordStart.Replace(modern ? name[1..] : name, "_").ToLowerInvariant();
    }

    public static bool TypesSecureText(IUiPathActivity activity) =>
        activity.TypeName == "TypeSecureText" || SecureInputs.Any(activity.IsSet) || activity.TextOf("IsPassword") == bool.TrueString;

    public static bool TypesText(IUiPathActivity activity) => TypedInputs.Any(activity.IsSet);

    public static string? InputOf(IUiPathActivity activity)
    {
        if (KindOf(activity) == UiPathActivityKind.Read)
        {
            return activity.TextOf("Attribute");
        }

        return TypesSecureText(activity) ? Masked : Inputs.Select(input => input(activity)).FirstOrDefault(text => !string.IsNullOrEmpty(text));
    }

    public static string? TargetOf(IUiPathActivity activity)
    {
        var target = activity.Target switch
        {
            ModernTarget modern => FirstSet(modern.FriendlyName, modern.Text, modern.Selector),
            ClassicTarget classic => FirstSet(NodesOf(classic.Selector).LastOrDefault()?.Name, classic.Selector),
            _ => null,
        };
        return target is null ? null : Cut(target);
    }

    public static string GroupOf(IUiPathActivity activity)
    {
        // A selector that starts at the top-level window names its application there. A Modern UiPath activity, or a
        // Classic one inside a scope, starts below the window.
        var belowTheWindow = NodesOf(activity.Target?.Selector).SkipWhile((node, index) => index == 0 && node.NamesApplication);
        return belowTheWindow.SkipLast(1).LastOrDefault(node => node.Name is not null)?.Name ?? "root";
    }

    internal static string Cut(string text) => text.Length > FieldLimit ? text[..FieldLimit] : text;

    // A selector the author computes arrives as its expression's text. That holds pieces of a selector, and isn't one.
    private static IEnumerable<SelectorNode> NodesOf(string? selector) =>
        Node.Matches(selector?.Trim() is { } written && written.StartsWith('<') && written.EndsWith('>') ? written : "").Select(node =>
        {
            var attributes = Attribute.Matches(node.Groups["attributes"].Value).ToDictionary(found => found.Groups["name"].Value, found => found.Groups["value"].Value);
            var name = Names.Select(attributes.GetValueOrDefault).Select(WebUtility.HtmlDecode).FirstOrDefault(text => !string.IsNullOrEmpty(text));
            return new SelectorNode(name, attributes.ContainsKey("app"));
        });

    private static string? FirstSet(params string?[] texts) => texts.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));

    private static string? Unless(string? text, params string[] defaults) => defaults.Contains(text) ? null : text;

    private static string? Joined(string? first, string? second) => FirstSet(string.Join(' ', new[] { first, second }.Where(text => !string.IsNullOrEmpty(text))));

    private static string WithModifiers(string? modifiers, string key) =>
        string.Join('+', (modifiers ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(modifier => modifier != "None").Append(key)).ToLowerInvariant();

    private sealed record SelectorNode(string? Name, bool NamesApplication);
}
