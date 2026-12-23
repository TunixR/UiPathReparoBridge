using System.Activities;
using System.Activities.Statements;
using System.Activities.Validation;
using System.Collections;
using Reparo.UiPathBridge.Core;
using static Reparo.UiPathBridge.Activities.Problem;
using static Reparo.UiPathBridge.Activities.ValidationRule;

namespace Reparo.UiPathBridge.Activities;

internal static class ValidationRules
{
    private static readonly ValidationRule[] Rules =
    {
        Error<ReparoBlock>("RP-VAL-001", (_, placed) => Misplaced(placed, Misplacement.OutsideTask, name =>
            $"{name} is outside any Reparo Task. Put it in one. A card or another scope goes around Reparo Activities.")),
        Error<ReparoBlock>("RP-VAL-002", (_, placed) => Misplaced(placed, Misplacement.ControlFlow, name =>
            $"{name} is UiPath's own way to branch, loop or run in parallel, which Reparo can't follow. Use Reparo If, Reparo Switch, Reparo For Each or Reparo While.")),
        Error<ReparoBlock>("RP-VAL-003", (_, placed) => Misplaced(placed, Misplacement.ScopeInActivity, name =>
            $"{name} is inside a Reparo Activity. Put it around the Reparo Activity.")),
        Error<ReparoBlock>("RP-VAL-004", (block, placed) => When(
            block is not (ReparoProcess or ReparoTask or ReparoJump) && !placed.IsInside<ReparoBlock>(),
            "This block is outside a Reparo Process. Put it in one.")),
        Error<ReparoTask>("RP-VAL-005", (_, placed) => When(!placed.IsInside<ReparoActivity>(), "This Reparo Task is outside a Reparo Activity. Put it in one.")),
        Error<ReparoProcess>("RP-VAL-006", (_, placed) => When(
            placed.IsInside<ReparoProcess>(),
            "This Reparo Process is inside another. Move it to a workflow file of its own, and invoke that from a Reparo Subprocess.")),
        Error<ReparoActivity>("RP-VAL-007", (_, placed) => When(placed.IsInside<ReparoActivity>(), "This Reparo Activity is inside another. Put one after the other.")),
        Error<ReparoTask>("RP-VAL-008", (task, _) => InPlainTask(task, BodyPart.Block, name =>
            $"{name} is inside this Reparo Task. A Task holds only UiPath activities, so put it before or after the Task.")),
        Error<ReparoTask>("RP-VAL-009", (task, _) => InPlainTask(task, BodyPart.OwnBody, name =>
            $"{name} holds UiPath activities of its own. Give each action a Reparo Task, and branch or loop between them with Reparo's blocks.")),
        Error<ReparoTask>("RP-VAL-010", (task, _) => InPlainTask(task, BodyPart.Card, name =>
            $"{name} is inside this Reparo Task. It would close its application before Reparo sees a failure, so put it around the Reparo Activity.")),
        Error<ReparoTask>("RP-VAL-011", (task, _) => InPlainTask(task, BodyPart.Invoke, name =>
            $"{name} is inside this Reparo Task. Put it in a Reparo Subprocess.")),
        Error<ReparoSubprocess>("RP-VAL-012", (subprocess, _) => When(
            subprocess.Body?.Role() != UiPathActivityRole.Invoke,
            subprocess.Body is { } body
                ? $"{Name(body)} is inside this Reparo Subprocess. Put only one Invoke Workflow File in it, with nothing around it."
                : "This Reparo Subprocess is empty. Put one Invoke Workflow File in it.")),
        Error<ReparoBlock>("RP-VAL-013", (_, placed) => placed.UiPathJumps.Select(jump =>
            new Problem($"{Name(jump)} acts only on UiPath's loops. Use Reparo Break or Reparo Continue."))),
        Error<ReparoJump>("RP-VAL-014", (_, placed) => When(
            !placed.Parents.OfType<ReparoBlock>().Any(parent => parent.Shape.IsLoop()),
            "This block is outside a Reparo loop. Put it in a Reparo For Each or a Reparo While.")),
        Error<ReparoSubprocess>("RP-VAL-015", (subprocess, _) => InstrumentedAgainstItsFile(subprocess)),
        Error<ReparoBlock>("RP-VAL-016", (block, _) => block.DecidedBy is (var property, null)
            ? new[] { new Problem($"This block has no {property}. Without it, the block can't tell what to run.", property) }
            : Array.Empty<Problem>()),
        Error<ReparoForEach>("RP-VAL-017", (loop, placed) => OverIsAList(loop, placed)),
        Error<ReparoForEach>("RP-VAL-018", (loop, placed) => ItemTakesTheItems(loop, placed)),
        Warning<ReparoTask>("RP-VAL-019", (task, _) => MoreThanOneAction(task)),
        Warning<ReparoTask>("RP-VAL-020", (task, _) => TaskBody.Of(task).OfKind(BodyPart.Step)
            .Where(step => UiPathActivities.NeverTellsItsFailure(LiveUiPathActivity.AsWritten(step)))
            .Select(step => new Problem($"{Name(step)} has ContinueOnError on. The Bridge can't tell whether a Classic UiPath activity then failed, so Reparo never sees it. Turn ContinueOnError off."))),
        Warning<ReparoTask>("RP-VAL-021", (task, _) => TaskBody.Of(task).Parts
            .Where(part => part is { Part: BodyPart.Step, InFinally: true } && part.Activity.Kind() != UiPathActivityKind.NotUi)
            .Select(part => new Problem($"{Name(part.Activity)} is in a Finally, which runs while Reparo looks at the screen. Move it to a Reparo Task of its own."))),
        Warning<ReparoTask>("RP-VAL-022", (task, placed) => SentVariablesInASecretTask(task, placed)),
        Warning<ReparoSubprocess>("RP-VAL-023", (subprocess, _) => When(
            Invoke(subprocess) is { } invoke && invoke.IsSet(UiPathActivities.WorkflowFileName) && subprocess.WrittenPath is null,
            "The path of the invoked file is an expression, so Studio can't check Instrumented. Set it yourself: on if the file has a Reparo Process.",
            nameof(ReparoSubprocess.Instrumented))),
        Warning<ReparoSubprocess>("RP-VAL-024", (subprocess, _) => When(
            !subprocess.Instrumented && Invoke(subprocess)?.TextOf("UnSafe") == bool.TrueString && FileHoldsReparoProcess(subprocess) != true,
            "The invoke is Isolated and Instrumented is off, so no failure in the file reaches Reparo. Turn Isolated off, or give the file a Reparo Process and turn Instrumented on.")),
        Warning<ReparoProcess>("RP-VAL-025", (process, _) => process.Variables
            .Where(variable => !VariablesCodec.CanCarry(variable.Type) && !VariablesCodec.HoldsSecureString(variable.Type))
            .Select(variable => new Problem($"Reparo can't see or change Variable '{variable.Name}': a value of type {NameOf(variable.Type)} can't leave the run."))),
        Warning<ReparoBlock>("RP-VAL-026", (block, _) => When(
            block is not ReparoProcess && block.Arms.Any() && !block.Children.Any(WrittenActivities.DoesSomething),
            "This block holds nothing, so it does nothing.")),
        Warning<ReparoJump>("RP-VAL-027", (jump, placed) => NeverRunAfter(jump, placed)
            .Select(after => new Problem($"{Name(after)} never runs, because it comes after this block. Remove it, or put this block in a Reparo If."))),
    };

    /// <summary>What Studio shows on the block. A rule that throws stops only itself, and the last message names it.</summary>
    public static IEnumerable<ValidationError> Check(ReparoBlock block, IReadOnlyList<Activity> parents)
    {
        // The Reparo Task already says that no block goes inside it.
        if (parents.OfType<ReparoTask>().Any())
        {
            return Array.Empty<ValidationError>();
        }

        var placed = PlacedBlock.Of(block, parents);
        var (shown, stopped) = (new List<ValidationError>(), new List<string>());
        foreach (var rule in Rules)
        {
            try
            {
                shown.AddRange(rule.Check(placed).Select(problem =>
                    new ValidationError($"{rule.Code}: {problem.Message}", rule.Severity == Severity.Warning, problem.Property)).ToList());
            }
            catch (Exception exception)
            {
                // A rule reads the properties of any package's activities, and those run the package's own code.
                stopped.Add($"{rule.Code} ({(exception.InnerException ?? exception).GetType().Name})");
            }
        }

        return stopped.Count == 0
            ? shown
            : shown.Append(new($"RP-VAL-028: Studio couldn't check this block for {string.Join(", ", stopped)}. Look these up in the guide, and check them yourself.", isWarning: true));
    }

    private static IEnumerable<Problem> InPlainTask(ReparoTask task, BodyPart part, Func<string, string> message) =>
        task is ReparoSubprocess ? Array.Empty<Problem>() : TaskBody.Of(task).OfKind(part).Select(activity => new Problem(message(Name(activity))));

    private static IEnumerable<Problem> Misplaced(PlacedBlock placed, Misplacement misplacement, Func<string, string> message) =>
        placed.MisplacedActivities.Where(found => found.Misplacement == misplacement).Select(found => new Problem(message(Name(found.Activity))));

    private static IUiPathActivity? Invoke(ReparoSubprocess subprocess) =>
        subprocess.Body?.Role() == UiPathActivityRole.Invoke ? LiveUiPathActivity.AsWritten(subprocess.Body) : null;

    private static IEnumerable<Problem> InstrumentedAgainstItsFile(ReparoSubprocess subprocess)
    {
        var holdsProcess = FileHoldsReparoProcess(subprocess);
        return When(
            holdsProcess == !subprocess.Instrumented,
            holdsProcess == true
                ? $"'{subprocess.WrittenPath}' has a Reparo Process, but Instrumented is off. Turn it on."
                : $"'{subprocess.WrittenPath}' has no Reparo Process, but Instrumented is on. Turn it off.",
            nameof(ReparoSubprocess.Instrumented));
    }

    private static bool? FileHoldsReparoProcess(ReparoSubprocess subprocess) =>
        StudioProject.Directory is { } project ? subprocess.FileHoldsReparoProcess(project) : null;

    private static IEnumerable<Problem> OverIsAList(ReparoForEach loop, PlacedBlock placed) =>
        NamesAVariable(loop.ForEach.Over, nameof(ReparoForEach.Over), placed, over => When(
            !typeof(IList).IsAssignableFrom(over.Type),
            $"'{over.Name}' has the type {NameOf(over.Type)}, which is not a list or an array.",
            nameof(ReparoForEach.Over)));

    private static IEnumerable<Problem> ItemTakesTheItems(ReparoForEach loop, PlacedBlock placed) =>
        NamesAVariable(loop.ForEach.Item, nameof(ReparoForEach.Item), placed, item =>
        {
            var over = placed.ProcessVariables.FirstOrDefault(variable => variable.Name == loop.ForEach.Over);
            var items = over?.Type.GetInterfaces().FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IList<>))?.GetGenericArguments()[0];
            return items is null || item.Type.IsAssignableFrom(items) || items.IsAssignableFrom(item.Type)
                ? Array.Empty<Problem>()
                : new[] { new Problem($"'{item.Name}' has the type {NameOf(item.Type)}, but the items of '{over!.Name}' have the type {NameOf(items)}.", nameof(ReparoForEach.Item)) };
        });

    private static IEnumerable<Problem> NamesAVariable(string name, string property, PlacedBlock placed, Func<Variable, IEnumerable<Problem>> check) =>
        !placed.IsInside<ReparoProcess>() ? Array.Empty<Problem>()
        : name.Length == 0 ? new[] { new Problem($"{property} is blank. Write the name of a Variable of the Reparo Process in it.", property) }
        : placed.ProcessVariables.FirstOrDefault(variable => variable.Name == name) is { } variable ? check(variable)
        : new[] { new Problem($"'{name}' is not a Variable of the Reparo Process. {property} takes only the name of one, in the same upper and lower case.", property) };

    private static IEnumerable<Problem> MoreThanOneAction(ReparoTask task)
    {
        var actions = ActionsOfOneEvent.In(task.Body).Actions;
        return When(
            actions.Count > 1,
            $"This Reparo Task has {actions.Count} actions: {string.Join(", ", actions.Select(Name))}. If more than one succeeds, the Task fails. Give each a Reparo Task of its own.");
    }

    private static IEnumerable<Problem> SentVariablesInASecretTask(ReparoTask task, PlacedBlock placed)
    {
        var steps = TaskBody.Of(task).Parts.Select(part => part.Activity).ToList();
        return !task.Secret && !steps.Any(ReparoTask.ItselfTypesSecureText)
            ? Array.Empty<Problem>()
            : placed.ProcessVariables.Where(variable => VariablesCodec.CanCarry(variable.Type) && steps.Any(step => step.Uses(variable)))
                .Select(variable => new Problem($"This Task is Secret, but uses Variable '{variable.Name}', which Reparo gets in plain text. Keep the secret in a SecureString."));
    }

    private static IEnumerable<Activity> NeverRunAfter(ReparoJump jump, PlacedBlock placed)
    {
        IEnumerable<Activity> siblings = (placed.Parents.Count == 0 ? null : placed.Parents[0]) switch
        {
            ReparoBlock block => block.Arms.Select(arm => arm.Body).First(body => body.Contains(jump)),
            Sequence sequence => sequence.Activities,
            _ => Array.Empty<Activity>(),
        };
        return siblings.SkipWhile(sibling => sibling != jump).Skip(1).Where(WrittenActivities.DoesSomething);
    }

    private static string NameOf(Type type) =>
        type.IsGenericType ? $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(NameOf))}>" : type.Name;
}
