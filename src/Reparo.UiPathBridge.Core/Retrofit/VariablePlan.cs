using System.Xml.Linq;
using static Reparo.UiPathBridge.Core.XamlNames;

namespace Reparo.UiPathBridge.Core;

internal sealed record DeclaredVariable(string Name, string NameOnProcess, ScopeStart? Start);

internal sealed record ScopeStart(string? Scope, string SetBy, bool IsComputed, int Loops);

internal sealed record TaskVariable(string Scope, string Name, string UsedIn);

/// <summary>
/// What becomes of the author's variables. Only the blocks show which Task uses a variable, so a trial adds them to a
/// copy, where each variable keeps apart from the others under a name of its own and is set where its scope starts.
/// </summary>
internal sealed record VariablePlan(bool KeepsAllApart, IReadOnlyList<TaskVariable> InTasks)
{
    public static readonly VariablePlan Trial = new(KeepsAllApart: true, Array.Empty<TaskVariable>());

    /// <summary>Keeps in its Task each variable that means the same there: only that Task uses it, and once each time its scope starts.</summary>
    public static VariablePlan After(XElement trial, IReadOnlyList<DeclaredVariable> declared, XElement workflow, VariableUses uses)
    {
        var arguments = MovedVariables.ArgumentNamesOf(workflow);
        var authorsIds = workflow.DescendantsAndSelf().Select(WrittenXaml.Id).OfType<string>().ToHashSet();
        var usesOf = declared.ToDictionary(variable => variable, variable => uses.In(trial, variable.NameOnProcess).ToList());
        return new(KeepsAllApart: false, declared.Select(InItsTask).OfType<TaskVariable>().ToList());

        TaskVariable? InItsTask(DeclaredVariable variable)
        {
            if (variable.Start is not { Scope: { } scope } start || arguments.Contains(variable.Name))
            {
                return null;
            }

            var set = trial.Descendants().First(element => element.Id() == start.SetBy);
            var used = usesOf[variable].Where(use => !use.Ancestors().Contains(set)).ToList();
            if (used.Count == 0 || TaskAround(used[0]) is not { } task || !used.TrueForAll(use => TaskAround(use) == task && !IsInAMadeUpAssign(use) && !IsTurnedOff(use)))
            {
                return null;
            }

            var startsOnceForEachRun = task.LoopsAround() == start.Loops;
            var meetsAnotherOfItsName = declared.Any(other => other != variable && IsSameName(other, variable) && usesOf[other].Exists(use => TaskAround(use) == task));
            if (!startsOnceForEachRun || meetsAnotherOfItsName || (start.IsComputed && MayChangeBefore(set, task, scope)))
            {
                return null;
            }

            var usedIn = used[0].AncestorsAndSelf().TakeWhile(element => element != task).Select(WrittenXaml.Id).OfType<string>().FirstOrDefault(authorsIds.Contains);
            return usedIn is null ? null : new(scope, variable.Name, usedIn);
        }

        bool MayChangeBefore(XElement set, XElement task, string scope)
        {
            var ofItsScope = declared.Where(other => other.Start is { } start && start.Scope == scope && start.SetBy != set.Id()).ToList();
            var otherSets = ofItsScope.Select(other => other.Start!.SetBy).ToHashSet();
            return TaskAround(set) != task
                || ofItsScope.Exists(other => usesOf[other].Exists(use => use.Ancestors().Contains(set)))
                || task.Descendants().TakeWhile(element => element != set).Except(set.Ancestors())
                    .Any(element => !element.AncestorsAndSelf().Any(around => around.Id() is { } id && otherSets.Contains(id)));
        }
    }

    private static XElement? TaskAround(XElement element) => element.Ancestors(Blocks + "ReparoTask").FirstOrDefault();

    private static bool IsInAMadeUpAssign(XElement use) => use.Ancestors().Any(around => around.TypeName() == "Assign" && around.IsMadeUp());

    // Whether a step that is turned off is in a Task depends on what waits for that Task, which the trial adds to.
    private static bool IsTurnedOff(XElement use) => use.AncestorsAndSelf().Any(around => around.Role() == UiPathActivityRole.Comment);

    private static bool IsSameName(DeclaredVariable one, DeclaredVariable other) => string.Equals(one.Name, other.Name, StringComparison.OrdinalIgnoreCase);
}
