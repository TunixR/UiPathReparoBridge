using System.Xml.Linq;
using static Reparo.UiPathBridge.Core.XamlNames;

namespace Reparo.UiPathBridge.Core;

internal enum RetrofitShape
{
    Nothing,
    Sequence,
    If,
    Switch,
    ForEach,
    While,
    Break,
    Continue,
    Invoke,
    PartOfATask,
    Scope,
    EmptyScope,
    NoBlockForIt,
}

/// <summary>What an activity is and holds, in the XAML of the workflow file the author wrote.</summary>
internal static class WrittenXaml
{
    private static readonly HashSet<string> UnnamedSequences = new() { "", "Sequence", "Body", "Do", "Then", "Else", "Try" };

    private static readonly Dictionary<string, RetrofitShape> WithABlock = new()
    {
        ["If"] = RetrofitShape.If,
        ["Switch"] = RetrofitShape.Switch,
        ["ForEach"] = RetrofitShape.ForEach,
        ["ForEachRow"] = RetrofitShape.ForEach,
        ["While"] = RetrofitShape.While,
        ["DoWhile"] = RetrofitShape.While,
        ["InterruptibleWhile"] = RetrofitShape.While,
        ["InterruptibleDoWhile"] = RetrofitShape.While,
        ["Break"] = RetrofitShape.Break,
        ["Continue"] = RetrofitShape.Continue,
    };

    public static UiPathActivityRole Role(this XElement activity) => UiPathActivities.RoleOf(new XamlUiPathActivity(activity));

    public static UiPathActivityKind Kind(this XElement activity) => UiPathActivities.KindOf(new XamlUiPathActivity(activity));

    public static string? TextOf(this XElement activity, string property) => new XamlUiPathActivity(activity).TextOf(property);

    public static string TypeName(this XElement activity) => activity.Name.LocalName;

    public static string NameOf(this XElement activity) => (string?)activity.Attribute(DisplayName) is { Length: > 0 } name ? name : activity.TypeName();

    /// <summary>The name the author gave a Sequence, or null when it has the one UiPath gave it.</summary>
    public static string? AuthorsName(this XElement sequence) => UnnamedSequences.Contains(sequence.NameOf()) ? null : sequence.NameOf();

    public static string? Id(this XElement element) => (string?)element.Attribute(IdRef) ?? (string?)element.Element(IdRef);

    public static bool IsMadeUp(this XElement element) => element.NameOf().EndsWith(MadeUp, StringComparison.Ordinal);

    /// <summary>How many loops and Retry Scopes run it again, the author's and Reparo's.</summary>
    public static int LoopsAround(this XElement element) =>
        element.Ancestors().Count(around => !around.IsProperty() && (around.Role() == UiPathActivityRole.Loop || around.TypeName() is "RetryScope" or "ReparoWhile"));

    public static XElement? Property(this XElement owner, string name) => owner.Element(owner.Name + $".{name}");

    public static bool IsProperty(this XElement element) => element.Name.LocalName.Contains('.');

    public static bool IsSequence(this XElement activity) => activity.TypeName() is "Sequence" or "SequenceX";

    public static bool IsUi(this XElement activity) => activity.Role() == UiPathActivityRole.Step && activity.Kind() != UiPathActivityKind.NotUi;

    /// <summary>The activities it runs, without the empty Sequence that UiPath puts in a scope to drop activities in.</summary>
    public static IEnumerable<XElement> Steps(this XElement activity) =>
        activity.Role() == UiPathActivityRole.Comment ? Enumerable.Empty<XElement>() : StepsIn(activity).Where(step => !step.IsSequence() || StepsIn(step).Any());

    public static IEnumerable<XElement> WithAllSteps(this XElement activity) => activity.Steps().SelectMany(WithAllSteps).Prepend(activity);

    /// <summary>The steps that go in blocks: all but those in a Catch or Finally.</summary>
    public static IEnumerable<XElement> StepsForBlocks(this XElement activity) => activity.Steps().Except(activity.Handlers());

    public static IEnumerable<XElement> Handlers(this XElement activity) =>
        new[] { "Catches", "Finally" }.Select(activity.Property).OfType<XElement>().SelectMany(StepsIn);

    public static bool DoesSomething(this XElement activity) =>
        activity.IsSequence() ? StepsIn(activity).Any(DoesSomething) : activity.Role() != UiPathActivityRole.Comment;

    /// <summary>How many Reparo Tasks its UiPath UI activities need. An activity whose parts are activities, such as an Anchor Base, needs one.</summary>
    public static int UiActivities(this XElement activity) => InOneRun(activity).UiActivities;

    /// <summary>
    /// How many of its UiPath UI activities may all succeed in one run, and whether something may still fail once one of them has.
    /// Those in a Catch don't add to the Try's when the Try ends with its only one: the Catch then runs only if that one failed.
    /// </summary>
    private static (int UiActivities, bool MayFailAfterOne) InOneRun(XElement activity)
    {
        if (activity.TypeName() == "TryCatch")
        {
            var tried = InOrder(activity.StepsForBlocks());
            var caught = activity.Property("Catches")?.Elements().Select(handler => InOrder(StepsIn(handler))).MaxBy(handler => handler.UiActivities) ?? default;
            var guarded = tried is { UiActivities: 1, MayFailAfterOne: false } && caught.UiActivities <= 1 ? tried : Then(tried, caught);
            return activity.Property("Finally") is { } last ? Then(guarded, InOrder(StepsIn(last))) : guarded;
        }

        var inside = InOrder(activity.Steps());
        var all = activity.IsUi() ? Then(inside, (1, false)) : inside;
        return activity.Role() == UiPathActivityRole.Wrapper && !activity.IsSequence() && !activity.IsGuard() ? (Math.Min(all.UiActivities, 1), false)
            : activity.Property("Condition") is { } condition && condition.Descendants().Any(IsActivity) ? Then(all, default)
            : all;
    }

    private static (int UiActivities, bool MayFailAfterOne) InOrder(IEnumerable<XElement> steps) =>
        steps.Where(DoesSomething).Select(InOneRun).Aggregate((0, false), Then);

    private static (int UiActivities, bool MayFailAfterOne) Then((int UiActivities, bool MayFailAfterOne) first, (int UiActivities, bool MayFailAfterOne) next) =>
        (first.UiActivities + next.UiActivities, next.MayFailAfterOne || first.UiActivities > 0);

    public static RetrofitShape Shape(this XElement activity) => !activity.DoesSomething() ? RetrofitShape.Nothing : activity.Role() switch
    {
        UiPathActivityRole.Comment => RetrofitShape.Nothing,
        UiPathActivityRole.Invoke => RetrofitShape.Invoke,
        UiPathActivityRole.Loop when activity.HasALimit() => RetrofitShape.NoBlockForIt,
        UiPathActivityRole.ControlFlow or UiPathActivityRole.Loop or UiPathActivityRole.Jump => WithABlock.GetValueOrDefault(activity.TypeName(), RetrofitShape.NoBlockForIt),
        UiPathActivityRole.Card => Around(activity),
        UiPathActivityRole.Step when !activity.Steps().Any() => RetrofitShape.PartOfATask,
        UiPathActivityRole.Step => activity.Kind() == UiPathActivityKind.Check ? RetrofitShape.NoBlockForIt : Around(activity),
        UiPathActivityRole.Wrapper when activity.IsSequence() => RetrofitShape.Sequence,
        UiPathActivityRole.Wrapper when activity.FitsATask() && activity.UiActivities() <= 1 => RetrofitShape.PartOfATask,
        UiPathActivityRole.Wrapper => activity.IsGuard() ? Around(activity) : RetrofitShape.NoBlockForIt,
    };

    /// <summary>Whether a Reparo Activity can't hold it, because a scope in it goes around Reparo Activities.</summary>
    public static bool HoldsAScope(this XElement activity) => activity.Shape() switch
    {
        RetrofitShape.Scope or RetrofitShape.EmptyScope => true,
        RetrofitShape.Sequence or RetrofitShape.If or RetrofitShape.Switch or RetrofitShape.ForEach or RetrofitShape.While => activity.Steps().Any(HoldsAScope),
        RetrofitShape.Nothing or RetrofitShape.Break or RetrofitShape.Continue or RetrofitShape.Invoke or RetrofitShape.PartOfATask or RetrofitShape.NoBlockForIt => false,
    };

    /// <summary>Whether a Reparo Task may hold it.</summary>
    public static bool FitsATask(this XElement activity) => activity.Role() switch
    {
        UiPathActivityRole.Comment => true,
        UiPathActivityRole.Step => !activity.Steps().Any(),
        UiPathActivityRole.Wrapper => activity.Steps().All(FitsATask),
        UiPathActivityRole.Card or UiPathActivityRole.ControlFlow or UiPathActivityRole.Loop or UiPathActivityRole.Jump or UiPathActivityRole.Invoke => false,
    };

    // UiPath takes MaxIterations of 0 or less as none. Assigns can count a For Each's passes, but not before a While's Condition.
    private static bool HasALimit(this XElement loop) =>
        loop.TextOf("MaxIterations") is { } most && !(int.TryParse(most, out var passes) && passes <= 0)
        || (loop.TextOf(CurrentIndex) is not null && !loop.TypeName().StartsWith("ForEach", StringComparison.Ordinal));

    private static bool IsGuard(this XElement activity) => activity.TypeName() is "TryCatch" or "RetryScope";

    private static RetrofitShape Around(XElement scope) =>
        scope.StepsForBlocks().Any(DoesSomething) ? RetrofitShape.Scope : RetrofitShape.EmptyScope;

    // Studio gives each activity an IdRef, which tells one from a value such as a target. A Catch and an expression have one too.
    private static IEnumerable<XElement> StepsIn(XElement element) =>
        element.Elements().Where(child => !IsValue(child)).SelectMany(child => IsActivity(child) ? new[] { child } : StepsIn(child));

    private static bool IsActivity(XElement element) =>
        !element.IsProperty() && element.TypeName() != "Catch" && element.Id() is not null;

    private static bool IsValue(XElement element) =>
        element.Name == InArgument || element.Name == OutArgument || element.Name == ActivityFunc || element.Name.Namespace == CSharp || new[] { Variables, "Condition", "Expression" }.Contains(element.Name.LocalName.Split('.').ElementAtOrDefault(1));
}
