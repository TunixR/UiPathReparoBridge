using System.Xml.Linq;
using static Reparo.UiPathBridge.Core.XamlNames;

namespace Reparo.UiPathBridge.Core;

/// <summary>Puts the author's activities in Reparo's blocks, taking the file apart as it goes.</summary>
internal sealed class BlockBuilder
{
    private readonly Expressions expressions;
    private readonly IdRefs ids;
    private readonly RetrofitReport report;
    private readonly SavedReads savedReads;
    private readonly Func<string, bool> holdsReparoProcess;

    public BlockBuilder(Expressions expressions, IdRefs ids, RetrofitReport report, SavedReads savedReads, Func<string, bool> holdsReparoProcess) =>
        (this.expressions, this.ids, this.report, this.savedReads, this.holdsReparoProcess) = (expressions, ids, report, savedReads, holdsReparoProcess);

    private delegate IReadOnlyList<XElement> Level(IEnumerable<XElement> activities, Place place);

    public XElement ProcessOf(XElement body, string fileName, IEnumerable<XElement> variables)
    {
        var name = (body.IsSequence() ? body.AuthorsName() : null) ?? fileName;
        var process = ids.New(Blocks + "ReparoProcess", name);
        var steps = InProcess(body.IsSequence() ? ActivitiesIn(body) : new[] { body }, new(name, Recoverable: true));
        process.Add(Part(process, Variables, variables), Part(process, "Body", steps));
        if (body.IsSequence())
        {
            CopyAnnotation(body, process);
        }

        return process;
    }

    private IReadOnlyList<XElement> InProcess(IEnumerable<XElement> activities, Place place)
    {
        var (blocks, loose) = (new List<XElement>(), new List<XElement>());
        foreach (var activity in Opened(activities))
        {
            switch (activity.Shape())
            {
                case RetrofitShape.PartOfATask:
                case RetrofitShape.Invoke:
                    loose.Add(activity);
                    break;
                case RetrofitShape.Nothing when loose.Count > 0:
                    loose.Add(activity);
                    break;
                case RetrofitShape.Sequence when activity.HoldsAScope():
                    EndLoose();
                    report.Add(RetrofitNote.SequenceOpened, activity.NameOf());
                    blocks.AddRange(InProcess(ActivitiesIn(activity), place with { Name = activity.NameOf() }));
                    break;
                case RetrofitShape.Sequence:
                    EndLoose();
                    var block = Activity(activity.NameOf(), ActivitiesIn(activity), place, onlyTaskTakesTheName: true);
                    CopyAnnotation(activity, block);
                    blocks.Add(block);
                    break;
                case RetrofitShape.Scope:
                    EndLoose();
                    blocks.Add(Around(activity, place));
                    break;
                case RetrofitShape.If:
                case RetrofitShape.Switch:
                case RetrofitShape.ForEach:
                case RetrofitShape.While:
                case RetrofitShape.Break:
                case RetrofitShape.Continue:
                case RetrofitShape.EmptyScope:
                case RetrofitShape.NoBlockForIt:
                case RetrofitShape.Nothing:
                default:
                    EndLoose();
                    blocks.Add(AtEitherLevel(activity, InProcess, place));
                    break;
            }
        }

        EndLoose();
        return blocks;

        void EndLoose()
        {
            if (loose.Count > 0)
            {
                blocks.Add(Activity($"{place.Name}: steps {MadeUp}", loose, place, onlyTaskTakesTheName: false));
                loose.Clear();
            }
        }
    }

    private XElement Activity(string name, IEnumerable<XElement> activities, Place place, bool onlyTaskTakesTheName)
    {
        var block = ids.New(Blocks + "ReparoActivity", name);
        if (!place.Recoverable)
        {
            block.SetAttributeValue("Recoverable", "False");
        }

        var steps = InActivity(activities, place with { Name = name });
        block.Add(Part(block, "Body", onlyTaskTakesTheName ? NamedIfAlone(steps, name) : steps));
        return block;
    }

    private IReadOnlyList<XElement> InActivity(IEnumerable<XElement> activities, Place place)
    {
        var (blocks, waiting) = (new List<XElement>(), new List<XElement>());
        var left = new Queue<XElement>(Opened(activities));
        while (left.TryDequeue(out var activity))
        {
            switch (activity.Shape())
            {
                case RetrofitShape.PartOfATask when activity.UiActivities() > 0:
                    waiting.Add(activity);
                    if (left.TryPeek(out var next) && savedReads.IsSavedBy(activity, next))
                    {
                        waiting.Add(left.Dequeue());
                    }

                    blocks.Add(Task(UiActivityIn(activity).NameOf(), waiting));
                    waiting.Clear();
                    break;
                case RetrofitShape.PartOfATask:
                    waiting.Add(activity);
                    break;
                case RetrofitShape.Nothing when waiting.Count > 0:
                    waiting.Add(activity);
                    break;
                case RetrofitShape.Sequence when activity.FitsATask() && activity.UiActivities() == 0:
                    waiting.Add(activity);
                    break;
                case RetrofitShape.Sequence:
                    var name = activity.NameOf();
                    var steps = NamedIfAlone(InActivity(waiting.Concat(ActivitiesIn(activity)).ToList(), place with { Name = name }), name);
                    waiting.Clear();
                    blocks.Add(IsOneTask(steps) ? steps[0] : Emptied(activity, steps));
                    break;
                case RetrofitShape.Invoke:
                    EndWaiting();
                    blocks.Add(Subprocess(activity));
                    break;
                case RetrofitShape.If:
                case RetrofitShape.Switch:
                case RetrofitShape.ForEach:
                case RetrofitShape.While:
                case RetrofitShape.Break:
                case RetrofitShape.Continue:
                case RetrofitShape.Scope:
                case RetrofitShape.EmptyScope:
                case RetrofitShape.NoBlockForIt:
                case RetrofitShape.Nothing:
                default:
                    EndWaiting();
                    blocks.Add(AtEitherLevel(activity, InActivity, place));
                    break;
            }
        }

        EndWaiting();
        return blocks;

        void EndWaiting()
        {
            if (waiting.Count > 0)
            {
                var names = waiting.Where(WrittenXaml.DoesSomething).Select(WrittenXaml.NameOf).ToList();
                blocks.Add(Task(names.Count == 1 ? names[0] : $"{names[0]} to {names[^1]} {MadeUp}", waiting));
                waiting.Clear();
            }
        }
    }

    private XElement AtEitherLevel(XElement activity, Level level, Place place)
    {
        return activity.Shape() switch
        {
            RetrofitShape.If => If(activity, level, place),
            RetrofitShape.Switch => Switch(activity, level, place),
            RetrofitShape.ForEach => ForEach(activity, level, place),
            RetrofitShape.While => While(activity, level, place),
            RetrofitShape.Break or RetrofitShape.Continue => Jump(activity),
            RetrofitShape.NoBlockForIt => LeftAsItWas(RetrofitNote.NoBlockForIt),
            RetrofitShape.EmptyScope => LeftAsItWas(RetrofitNote.EmptyScope),
            RetrofitShape.Nothing => activity,
            RetrofitShape.Sequence or RetrofitShape.Invoke or RetrofitShape.PartOfATask or RetrofitShape.Scope =>
                throw new InvalidOperationException($"What '{activity.NameOf()}' becomes depends on the level it is at."),
        };

        XElement LeftAsItWas(RetrofitNote why)
        {
            report.Add(why, activity.NameOf(), activity.TypeName());
            if (activity.Role() != UiPathActivityRole.Loop)
            {
                foreach (var step in activity.Steps().ToList())
                {
                    ReplaceJumps(step, activity, inABranch: true);
                }
            }

            return activity;
        }
    }

    private XElement If(XElement activity, Level level, Place place)
    {
        var block = Replacing(activity, "ReparoIf", "Condition", "Then", "Else");
        block.Add(Arm("Then"), Arm("Else"));
        return block;

        XElement? Arm(string name)
        {
            var steps = activity.Property(name) is { } written ? level(ActivitiesIn(written), place with { Name = $"{activity.NameOf()}: {name}" }) : Array.Empty<XElement>();
            return steps.Count == 0 ? null : Part(block, name, steps);
        }
    }

    private XElement While(XElement activity, Level level, Place place)
    {
        var block = Replacing(activity, "ReparoWhile", "Condition", "Body", "MaxIterations");
        block.SetAttributeValue("CheckFirst", activity.TypeName().Contains("DoWhile", StringComparison.Ordinal) ? "False" : "True");
        block.Add(Part(block, "Body", level(activity.Steps(), place with { Name = activity.NameOf() })));
        return block;
    }

    private XElement Switch(XElement activity, Level level, Place place)
    {
        var block = Replacing(activity, "ReparoSwitch", "Expression", "Default");
        block.SetAttributeValue(TypeArguments, (string?)activity.Attribute(TypeArguments));
        var cases = activity.Elements().Where(@case => @case.Attribute(Key) is not null).ToList();
        block.Add(Part(block, "Cases", cases.Select(@case =>
        {
            var key = (string)@case.Attribute(Key)!;
            @case.SetAttributeValue(Key, null);
            var body = @case.Name == Xaml + "Null" ? new XElement(@case.Name) : One(new[] { @case }, key);
            body.SetAttributeValue(Key, key);
            return body;
        })));
        if (activity.Property("Default") is { } @default && ActivitiesIn(@default).ToList() is { Count: > 0 } steps)
        {
            block.Add(Part(block, "Default", new[] { One(steps, "Default") }));
        }

        return block;

        XElement One(IEnumerable<XElement> arm, string name)
        {
            var steps = level(arm, place with { Name = $"{activity.NameOf()}: {name}" });
            return steps.Count == 1 ? new XElement(steps[0]) : InASequence(null, steps);
        }
    }

    private XElement ForEach(XElement activity, Level level, Place place)
    {
        var block = Replacing(activity, "ReparoForEach", null, "Values", "DataTable", "Body", CurrentIndex, "MaxIterations");
        var (over, item) = activity.Annotation<LoopVariables>()!;
        var list = expressions.TypeIn("System.Collections", "sc", "IList");
        block.Add(
            Part(block, "Over", new[] { expressions.In(list, over) }),
            Part(block, "Item", new[] { expressions.In("x:Object", item) }),
            Part(block, "Body", level(activity.Steps(), place with { Name = activity.NameOf() })));
        return block;
    }

    private XElement Around(XElement scope, Place place)
    {
        var isGuard = scope.Role() == UiPathActivityRole.Wrapper;
        if (isGuard)
        {
            report.Add(RetrofitNote.RecoverableOff, scope.NameOf(), scope.TypeName());
        }

        var inside = new Place(scope.NameOf(), place.Recoverable && !isGuard);
        foreach (var step in scope.StepsForBlocks().ToList())
        {
            var isUnnamed = step.IsSequence() && step.AuthorsName() is null;
            var steps = InProcess(isUnnamed ? ActivitiesIn(step) : new[] { step }, inside);
            step.ReplaceWith(isUnnamed ? Emptied(step, steps) : InASequence("Do", steps));
        }

        foreach (var handler in scope.Handlers().ToList())
        {
            ReplaceJumps(handler, scope, inABranch: false);
        }

        return scope;
    }

    // Such a jump leaves a loop that is a Reparo loop now, unless it has a UiPath loop around it in the handler.
    private void ReplaceJumps(XElement activity, XElement holder, bool inABranch)
    {
        var role = activity.Role();
        if (role == UiPathActivityRole.Jump && inABranch)
        {
            report.Add(RetrofitNote.JumpLeftBehind, activity.NameOf(), holder.NameOf());
        }
        else if (role == UiPathActivityRole.Jump)
        {
            activity.ReplaceWith(Jump(activity));
        }
        else if (role != UiPathActivityRole.Loop)
        {
            foreach (var step in activity.Steps().ToList())
            {
                ReplaceJumps(step, holder, inABranch || role == UiPathActivityRole.ControlFlow || activity.IsUi());
            }
        }
    }

    private XElement Jump(XElement activity)
    {
        var block = ids.New(Blocks + $"Reparo{activity.TypeName()}", activity.NameOf());
        CopyAnnotation(activity, block);
        return block;
    }

    private XElement Task(string name, IReadOnlyCollection<XElement> activities)
    {
        var task = ids.New(Blocks + "ReparoTask", name);
        task.Add(Part(task, "Body", activities.Count == 1 ? activities : new[] { InASequence(name, activities) }));
        return task;
    }

    private XElement Subprocess(XElement invoke)
    {
        var subprocess = ids.New(Blocks + "ReparoSubprocess", invoke.NameOf());
        // An expression is in brackets, or in a property element. Studio writes a path as an attribute.
        var path = (string?)invoke.Attribute(UiPathActivities.WorkflowFileName);
        var isWritten = path is not null && !Expressions.IsBracketed(path);
        if (!isWritten)
        {
            report.Add(RetrofitNote.PathIsAnExpression, invoke.NameOf());
        }

        subprocess.SetAttributeValue("Instrumented", isWritten && holdsReparoProcess(path!.Trim()) ? "True" : "False");
        subprocess.Add(Part(subprocess, "Body", new[] { invoke }));
        return subprocess;
    }

    /// <summary>The block for a branch or loop, with its condition. Reports each other setting that is lost with the UiPath activity.</summary>
    private XElement Replacing(XElement activity, string type, string? condition, params string[] parts)
    {
        var block = ids.New(Blocks + type, activity.NameOf());
        CopyAnnotation(activity, block);
        if (condition is not null)
        {
            block.Add(activity.Attribute(condition), activity.Property(condition) is { } written ? Part(block, condition, written.Nodes()) : null);
        }

        foreach (var setting in SettingsOf(activity).Except(parts).Where(setting => setting != DisplayName && setting != condition))
        {
            report.Add(RetrofitNote.SettingDropped, activity.NameOf(), setting);
        }

        return block;
    }

    private static IEnumerable<string> SettingsOf(XElement activity)
    {
        var attributes = activity.Attributes().Where(attribute => attribute.Name.NamespaceName.Length == 0 && attribute.Value != XamlUiPathActivity.Null);
        var elements = activity.Elements().Where(element => element.Name.LocalName.StartsWith($"{activity.TypeName()}.", StringComparison.Ordinal) && element.Elements().Any(value => value.Name != Xaml + "Null"));
        return attributes.Select(attribute => attribute.Name.LocalName).Concat(elements.Select(element => element.Name.LocalName.Split('.')[1]));
    }

    private static IEnumerable<XElement> Opened(IEnumerable<XElement> activities) =>
        activities.SelectMany(activity => activity.Shape() == RetrofitShape.Sequence && activity.AuthorsName() is null ? Opened(ActivitiesIn(activity)) : new[] { activity });

    private static IEnumerable<XElement> ActivitiesIn(XElement holder) => holder.Elements().Where(element => !element.IsProperty() && element.Name.Namespace != Xaml);

    private static XElement UiActivityIn(XElement activity) => activity.WithAllSteps().First(WrittenXaml.IsUi);

    private static bool IsOneTask(IReadOnlyList<XElement> blocks) => blocks.Count == 1 && blocks[0].Name == Blocks + "ReparoTask";

    private static IReadOnlyList<XElement> NamedIfAlone(IReadOnlyList<XElement> blocks, string name)
    {
        if (IsOneTask(blocks))
        {
            blocks[0].SetAttributeValue(DisplayName, name);
        }

        return blocks;
    }

    private XElement InASequence(string? name, IEnumerable<XElement> activities)
    {
        var sequence = ids.New(Sequence, name);
        sequence.Add(activities);
        return sequence;
    }

    private static XElement Emptied(XElement sequence, IEnumerable<XElement> steps)
    {
        var filled = new XElement(sequence.Name, sequence.Attributes(), sequence.Elements().Where(WrittenXaml.IsProperty));
        filled.Add(steps);
        return filled;
    }

    private static XElement Part(XElement block, string name, IEnumerable<object> content) => new(block.Name + $".{name}", content);

    private static void CopyAnnotation(XElement from, XElement to) => to.Add(from.Attribute(Annotation));

    private sealed record Place(string Name, bool Recoverable);
}
