using System.Collections.Immutable;
using System.Xml.Linq;
using static Reparo.UiPathBridge.Core.XamlNames;

namespace Reparo.UiPathBridge.Core;

internal sealed record LoopVariables(string Over, string Item);

/// <summary>
/// Moves the author's variables onto Reparo Process, but for those the plan keeps in the one Task that uses them.
/// Assigns in the author's own Sequences keep what UiPath did as a scope started: they set each moved variable again there.
/// </summary>
internal sealed class MovedVariables
{
    private readonly Expressions expressions;
    private readonly IdRefs ids;
    private readonly RetrofitReport report;
    private readonly VariableUses uses;
    private readonly VariablePlan plan;
    private readonly HashSet<string> written;
    private readonly Dictionary<string, string> types = new(StringComparer.OrdinalIgnoreCase);
    private readonly IReadOnlySet<string> arguments;
    private readonly List<XElement> moved = new();
    private readonly List<DeclaredVariable> declared = new();
    private readonly List<(XElement Variable, string UsedIn)> kept = new();

    public MovedVariables(XElement root, Expressions expressions, IdRefs ids, RetrofitReport report, VariableUses uses, VariablePlan plan)
    {
        (this.expressions, this.ids, this.report, this.uses, this.plan) = (expressions, ids, report, uses, plan);
        arguments = ArgumentNamesOf(root);
        written = new(
            root.Descendants().Where(element => element.Name == Variable || element.Name == DelegateInArgument).Select(variable => (string?)variable.Attribute("Name")).OfType<string>().Concat(arguments),
            StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<XElement> Moved => moved;

    public IReadOnlyList<DeclaredVariable> Declared => declared;

    public static IEnumerable<(string Name, string Type)> ArgumentsOf(XElement root) =>
        root.Elements(Xaml + "Members").Elements(Xaml + "Property").Select(argument => ((string?)argument.Attribute("Name") ?? "", (string?)argument.Attribute("Type") ?? ""));

    public static IReadOnlySet<string> ArgumentNamesOf(XElement root) => ArgumentsOf(root).Select(argument => argument.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public void MoveFrom(XElement body)
    {
        var inScope = ImmutableHashSet.Create<string>(StringComparer.OrdinalIgnoreCase);
        // A Sequence at the root starts once, with Reparo Process, so its variables keep their Defaults.
        if (!plan.KeepsAllApart && body.Shape() == RetrofitShape.Sequence && body.Property(Variables) is { } atTheRoot)
        {
            foreach (var variable in LeavingTheirScope(body, atTheRoot))
            {
                inScope = inScope.Add(Declare(variable, body, inScope).Name);
                variable.Remove();
                moved.Add(variable);
            }

            atTheRoot.Remove();
        }

        Move(body, inScope);
    }

    public void DeclareInTasks(XElement process)
    {
        foreach (var (variable, usedIn) in kept)
        {
            var body = process.Descendants().First(element => element.Id() == usedIn).Ancestors(Blocks + "ReparoTask").Single().Property("Body")!;
            var sequence = body.Elements().Single();
            if (!sequence.IsSequence())
            {
                sequence = ids.New(Sequence, null);
                sequence.Add(body.Elements());
                body.ReplaceNodes(sequence);
            }

            if (sequence.Property(Variables) is not { } variables)
            {
                variables = new XElement(sequence.Name + $".{Variables}");
                sequence.AddFirst(variables);
            }

            variables.Add(variable);
        }
    }

    private IReadOnlyList<XElement> LeavingTheirScope(XElement scope, XElement variables)
    {
        var leaving = new List<XElement>();
        foreach (var variable in variables.Elements())
        {
            if (plan.InTasks.FirstOrDefault(planned => planned.Name == (string)variable.Attribute("Name")! && planned.Scope == scope.Id()) is { } planned)
            {
                kept.Add((variable, planned.UsedIn));
            }
            else
            {
                leaving.Add(variable);
            }
        }

        return leaving;
    }

    private void Move(XElement activity, ImmutableHashSet<string> inScope)
    {
        var shape = activity.Shape();
        if (shape is not (RetrofitShape.Sequence or RetrofitShape.If or RetrofitShape.Switch or RetrofitShape.ForEach or RetrofitShape.While or RetrofitShape.Scope))
        {
            return;
        }

        inScope = MoveOwn(activity, shape, inScope);
        if (shape == RetrofitShape.ForEach)
        {
            inScope = MoveItem(activity, inScope);
        }

        foreach (var step in activity.StepsForBlocks().ToList())
        {
            Move(step, inScope);
        }

        if (shape == RetrofitShape.ForEach)
        {
            // Last, so that the count comes before the first values the variables in the loop get, which may use it.
            CountPasses(activity);
        }
    }

    private ImmutableHashSet<string> MoveOwn(XElement scope, RetrofitShape shape, ImmutableHashSet<string> inScope)
    {
        if (scope.Property(Variables) is not { } own)
        {
            return inScope;
        }

        var assigns = new List<XElement>();
        var loops = scope.LoopsAround();
        foreach (var variable in LeavingTheirScope(scope, own))
        {
            var writtenAs = (string)variable.Attribute("Name")!;
            var (name, type, isShared) = Declare(variable, scope, inScope);
            inScope = inScope.Add(name);
            var first = FirstValue(variable, type);
            if (first is not null || loops > 0 || isShared || plan.KeepsAllApart)
            {
                var assign = Assign(name, type, first ?? expressions.In(type, expressions.Unset));
                assigns.Add(assign);
                declared.Add(new(writtenAs, name, new(scope.Id(), assign.Id()!, IsComputed(first), loops)));
                report.Add(RetrofitNote.SetAtTheStart, name, scope.NameOf());
            }

            if (!isShared)
            {
                variable.Attributes().Where(attribute => attribute.Name.LocalName is "Default" or "Modifiers").Remove();
                variable.Elements().Remove();
                moved.Add(variable);
            }
        }

        own.Remove();
        if (shape == RetrofitShape.Sequence)
        {
            AddAtTheStart(scope, assigns);
        }
        else
        {
            AddBefore(scope, assigns);
        }

        return inScope;
    }

    private void CountPasses(XElement loop)
    {
        if (loop.TextOf(CurrentIndex) is not { } index || loop.StepsForBlocks().FirstOrDefault() is not { } body)
        {
            return;
        }

        const string Whole = "x:Int32";
        AddBefore(loop, new[] { Assign(index, Whole, expressions.In(Whole, "-1")) });
        var count = new[] { Assign(index, Whole, expressions.In(Whole, $"{index} + 1")) };
        if (body.IsSequence())
        {
            AddAtTheStart(body, count);
        }
        else
        {
            AddBefore(body, count);
        }

        report.Add(RetrofitNote.PassesCounted, loop.NameOf(), index);
    }

    private ImmutableHashSet<string> MoveItem(XElement loop, ImmutableHashSet<string> inScope)
    {
        var isOverRows = loop.TypeName() == "ForEachRow";
        var body = loop.Property("Body")?.Element(ActivityAction);
        var item = body?.Descendants(DelegateInArgument).FirstOrDefault() ?? new XElement(DelegateInArgument, new XAttribute("Name", "item"));
        var itemType = (string?)item.Attribute(TypeArguments) ?? (string?)loop.Attribute(TypeArguments) ?? "x:Object";
        var items = loop.TextOf(isOverRows ? "DataTable" : "Values") ?? expressions.Unset;

        var writtenAs = (string?)item.Attribute("Name") ?? "item";
        var (itemName, _, isShared) = Declare(NewVariable(writtenAs, itemType), body ?? loop, inScope, loop.NameOf());
        declared.Add(new(writtenAs, itemName, Start: null));
        if (!isShared)
        {
            moved.Add(NewVariable(itemName, itemType));
        }

        inScope = inScope.Add(itemName);
        if (!isOverRows && moved.FirstOrDefault(variable => (string?)variable.Attribute("Name") == items.Trim()) is { } list && IsAList((string)list.Attribute(TypeArguments)!))
        {
            loop.AddAnnotation(new LoopVariables(items.Trim(), itemName));
            return inScope;
        }

        var listType = expressions.TypeIn("System.Collections.Generic", "scg", $"List({itemType})");
        var (listName, isUsedAgain) = FreeName($"{itemName}_list", listType, inScope, isAuthors: false);
        if (!isUsedAgain)
        {
            moved.Add(NewVariable(listName, listType));
        }

        AddBefore(loop, new[] { Assign(listName, listType, expressions.In(listType, expressions.ListOf(itemType, isOverRows ? $"({items}).Rows" : items))) });
        loop.AddAnnotation(new LoopVariables(listName, itemName));
        report.Add(RetrofitNote.ListVariable, loop.NameOf(), listName);
        if (isOverRows)
        {
            report.Add(RetrofitNote.RowsUnseen, loop.NameOf(), itemName, listName);
        }

        return inScope.Add(listName);
    }

    // Two scopes that never run inside each other share a Variable, so that the author's expressions stay as they are.
    private (string Name, string Type, bool IsShared) Declare(XElement variable, XElement scope, ImmutableHashSet<string> inScope, string? of = null)
    {
        var name = (string)variable.Attribute("Name")!;
        var type = (string)variable.Attribute(TypeArguments)!;
        var (free, isShared) = FreeName(name, type, inScope, isAuthors: true);
        if (free != name)
        {
            variable.SetAttributeValue("Name", free);
            uses.Rename(scope, name, free);
            report.Add(RetrofitNote.Renamed, name, free, of ?? scope.NameOf());
        }
        else if (isShared)
        {
            report.Add(RetrofitNote.Shared, name, of ?? scope.NameOf());
        }

        return (free, type, isShared);
    }

    private (string Name, bool IsShared) FreeName(string name, string type, ImmutableHashSet<string> inScope, bool isAuthors)
    {
        foreach (var candidate in Enumerable.Range(2, int.MaxValue - 2).Select(number => $"{name}_{number}").Prepend(name))
        {
            if (types.TryGetValue(candidate, out var taken))
            {
                // Only the same spelling will do: Reparo For Each looks its Variables up by it.
                if (!plan.KeepsAllApart && taken == type && !inScope.Contains(candidate) && types.Keys.Contains(candidate, StringComparer.Ordinal))
                {
                    return (candidate, true);
                }
            }
            else if (!arguments.Contains(candidate) && ((isAuthors && candidate == name) || !written.Contains(candidate)))
            {
                types.Add(candidate, type);
                return (candidate, false);
            }
        }

        throw new InvalidOperationException($"No free name for Variable '{name}'.");
    }

    private static XElement? FirstValue(XElement variable, string type)
    {
        var argument = new XElement(InArgument, new XAttribute(TypeArguments, type));
        if ((string?)variable.Attribute("Default") is { } written && written != XamlUiPathActivity.Null)
        {
            // Text that isn't an expression keeps its spaces, and may be empty, only in a Literal.
            argument.Add(type == "x:String" && !Expressions.IsBracketed(written)
                ? new XElement(Activities + "Literal", new XAttribute(TypeArguments, type), new XAttribute("Value", written))
                : written);
            return argument;
        }

        if (variable.Property("Default")?.Elements().FirstOrDefault() is not { } expression || expression.Name == Xaml + "Null")
        {
            return null;
        }

        argument.Add(expression);
        return argument;
    }

    private static bool IsComputed(XElement? firstValue) =>
        firstValue is not null && (firstValue.Elements().SingleOrDefault() is { } expression ? expression.TypeName() != "Literal" : Expressions.IsBracketed(firstValue.Value));

    private XElement Assign(string variable, string type, XElement value)
    {
        var assign = ids.New(Activities + "Assign", $"Set {variable} {MadeUp}");
        assign.Add(new XElement(Activities + "Assign.To", expressions.Out(type, variable)), new XElement(Activities + "Assign.Value", value));
        return assign;
    }

    private static void AddAtTheStart(XElement sequence, IReadOnlyCollection<XElement> assigns)
    {
        if (sequence.Elements().LastOrDefault(element => element.IsProperty()) is { } properties)
        {
            properties.AddAfterSelf(assigns);
        }
        else
        {
            sequence.AddFirst(assigns);
        }
    }

    private void AddBefore(XElement activity, IReadOnlyCollection<XElement> assigns)
    {
        if (assigns.Count == 0)
        {
            return;
        }

        if (activity.Parent!.IsSequence())
        {
            activity.AddBeforeSelf(assigns);
            return;
        }

        var sequence = ids.New(Sequence, null);
        if (activity.Attribute(Key) is { } key)
        {
            key.Remove();
            sequence.Add(key);
        }

        activity.ReplaceWith(sequence);
        sequence.Add(assigns, activity);
    }

    private static XElement NewVariable(string name, string type) => new(Variable, new XAttribute(TypeArguments, type), new XAttribute("Name", name));

    private static bool IsAList(string type) => type.EndsWith("[]", StringComparison.Ordinal) || type.Split(':', 2)[^1].StartsWith("List(", StringComparison.Ordinal);
}
