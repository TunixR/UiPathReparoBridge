using System.Xml.Linq;
using System.Text.RegularExpressions;
using static Reparo.UiPathBridge.Core.XamlNames;

namespace Reparo.UiPathBridge.Core;

/// <summary>A workflow file with Reparo's blocks, or null when it was refused, and what the author has to know.</summary>
public sealed record RetrofittedWorkflow(XElement? Workflow, IReadOnlyList<RetrofitLine> Report);

public static class Retrofit
{
    private static readonly Regex SecretName = new(@"passw|pwd|\bpin\b|secret|token|\botp\b|credential", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Adds the blocks to a copy of a workflow file. <paramref name="holdsReparoProcess"/> tells whether the file at a
    /// path that an Invoke Workflow File has in it holds a Reparo Process, or will.
    /// </summary>
    public static RetrofittedWorkflow Of(XElement workflow, string fileName, Func<string, bool> holdsReparoProcess)
    {
        var root = new XElement(workflow);
        var body = BodyOf(root);
        if (Refusal(root, body) is { } refusal)
        {
            return new(null, new[] { refusal });
        }

        var report = new RetrofitReport();
        foreach (var careless in body!.WithAllSteps().Where(activity => activity.IsUi() && UiPathActivities.MayHaveFailed(new XamlUiPathActivity(activity))))
        {
            report.Add(RetrofitNote.ContinueOnError, careless.NameOf());
        }

        var trial = new XElement(root);
        var uses = new VariableUses(new Expressions(root));
        var declared = AddBlocks(trial, fileName, new RetrofitReport(), holdsReparoProcess, uses, VariablePlan.Trial);
        AddBlocks(root, fileName, report, holdsReparoProcess, uses, VariablePlan.After(BodyOf(trial)!, declared, root, uses));
        ReportWhatIsLeft(BodyOf(root)!, root, uses, report);
        return new(root, report.Lines);
    }

    internal static bool Refuses(XElement workflow) => Refusal(workflow, BodyOf(workflow)) is not null;

    private static IReadOnlyList<DeclaredVariable> AddBlocks(XElement root, string fileName, RetrofitReport report, Func<string, bool> holdsReparoProcess, VariableUses uses, VariablePlan plan)
    {
        var expressions = new Expressions(root);
        if (root.GetPrefixOfNamespace(Blocks) is null)
        {
            root.Add(new XAttribute(XNamespace.Xmlns + expressions.FreePrefix("r"), Blocks.NamespaceName));
        }

        var ids = new IdRefs(root);
        var variables = new MovedVariables(root, expressions, ids, report, uses, plan);
        variables.MoveFrom(BodyOf(root)!);
        // Moving them may have put a Sequence around the body, to set them in.
        var body = BodyOf(root)!;
        body.ReplaceWith(new BlockBuilder(expressions, ids, report, new SavedReads(uses, MovedVariables.ArgumentNamesOf(root)), holdsReparoProcess).ProcessOf(body, fileName, variables.Moved));
        variables.DeclareInTasks(BodyOf(root)!);
        return variables.Declared;
    }

    private static XElement? BodyOf(XElement root) => root.Elements().FirstOrDefault(element => !element.IsProperty() && element.Name.Namespace != Xaml);

    private static RetrofitLine? Refusal(XElement root, XElement? body) =>
        body is null ? RetrofitReport.Line(RetrofitNote.Unreadable, "it holds no activity")
        : root.Descendants().Any(element => element.Name.Namespace == Blocks) ? RetrofitReport.Line(RetrofitNote.HasBlocks)
        : body.TypeName() is "Flowchart" or "StateMachine" ? RetrofitReport.Line(RetrofitNote.RootIsADiagram, body.TypeName())
        : !body.WithAllSteps().Any(WrittenXaml.IsUi) ? RetrofitReport.Line(RetrofitNote.NoUiActivity)
        : null;

    private static void ReportWhatIsLeft(XElement process, XElement root, VariableUses variables, RetrofitReport report)
    {
        var tasks = process.Descendants(Blocks + "ReparoTask").ToList();
        foreach (var secure in process.Elements(process.Name + ".Variables").Elements().Where(variable => ((string?)variable.Attribute(TypeArguments))?.EndsWith(":SecureString", StringComparison.Ordinal) == true))
        {
            var name = (string)secure.Attribute("Name")!;
            var uses = tasks.Where(task => variables.In(task, name).Any()).Select(Quoted).ToList();
            report.Add(RetrofitNote.SecureString, name, uses.Count == 0 ? "none does now" : string.Join(", ", uses));
        }

        report.Add(RetrofitNote.Names, process.DescendantsAndSelf().Count(element => element.Name.Namespace == Blocks && element.IsMadeUp()));
        report.Add(RetrofitNote.Recoverable);
        var secret = tasks.Where(LooksSecret).Select(Quoted).ToList();
        report.Add(RetrofitNote.Secret, secret.Count == 0 ? "No name here looks like one." : $"Look at {string.Join(", ", secret)}.");
        var arguments = MovedVariables.ArgumentsOf(root).Where(argument => !argument.Type.StartsWith("OutArgument", StringComparison.Ordinal)).Select(argument => argument.Name).ToList();
        if (arguments.Count > 0)
        {
            report.Add(RetrofitNote.Arguments, string.Join(", ", arguments));
        }

        var counted = process.Descendants().Where(element => element.Name.Namespace == Blocks && !element.IsProperty()).GroupBy(block => block.TypeName()["Reparo".Length..]);
        report.Add(RetrofitNote.Blocks, process.NameOf(), string.Join(", ", counted.Select(blocks => $"{blocks.Count()} {blocks.Key}")));
    }

    // The Bridge itself makes a Task that types secure text Secret.
    private static bool LooksSecret(XElement task) =>
        !task.Descendants().Any(element => element.Attribute(IdRef) is not null && UiPathActivities.TypesSecureText(new XamlUiPathActivity(element)))
        && task.Descendants().Attributes(DisplayName).Append(task.Attribute(DisplayName)!).Any(name => SecretName.IsMatch(name.Value));

    private static string Quoted(XElement block) => $"'{block.NameOf()}'";
}
