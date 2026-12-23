using System.Activities;
using System.Activities.Statements;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal enum Misplacement
{
    OutsideTask,
    ControlFlow,
    ScopeInActivity,
}

internal sealed record MisplacedActivity(Activity Activity, Misplacement Misplacement);

/// <summary>A block in the author's workflow file, with the activities around it up to its Reparo Process, innermost first.</summary>
internal sealed record PlacedBlock(ReparoBlock Block, IReadOnlyList<Activity> Parents)
{
    public IEnumerable<MisplacedActivity> MisplacedActivities =>
        Block.Children.SelectMany(child => MisplacedIn(child, Block is ReparoActivity || IsInside<ReparoActivity>()));

    public IEnumerable<Activity> UiPathJumps => (Block is ReparoTask { Body: { } body } ? new[] { body } : Block.Children).SelectMany(UiPathJumpsIn);

    public IEnumerable<Variable> ProcessVariables => Parents.OfType<ReparoProcess>().FirstOrDefault()?.Variables ?? Enumerable.Empty<Variable>();

    public static PlacedBlock Of(ReparoBlock block, IReadOnlyList<Activity> parents) =>
        new(block, parents.Take(parents.TakeWhile(parent => parent is not ReparoProcess).Count() + 1).ToList());

    public bool IsInside<T>()
        where T : ReparoBlock => Parents.OfType<T>().Any();

    private static IEnumerable<MisplacedActivity> MisplacedIn(Activity activity, bool inActivity)
    {
        var holdsBlocks = BlockTree.BlocksIn(activity).Any();
        return activity switch
        {
            ReparoBlock => Nothing(),
            _ when activity.Role() == UiPathActivityRole.Jump || !activity.DoesSomething() => Nothing(),
            _ when activity.Branches() => Only(Misplacement.ControlFlow),
            Sequence when holdsBlocks => activity.Steps().SelectMany(step => MisplacedIn(step, inActivity)),
            _ when inActivity => Only(holdsBlocks || activity.IsScope() ? Misplacement.ScopeInActivity : Misplacement.OutsideTask),
            TryCatch { Try: { } tried } when holdsBlocks =>
                MisplacedIn(tried, inActivity).Concat(activity.Steps().Where(step => step != tried).SelectMany(MisplacedInHandler)),
            _ when holdsBlocks => activity.Steps().SelectMany(step => MisplacedIn(step, inActivity)),
            _ when activity.IsScope() && activity.Steps().Any() => StepsWithoutTheirSequence(activity).SelectMany(step => MisplacedIn(step, inActivity)),
            _ => Only(Misplacement.OutsideTask),
        };

        IEnumerable<MisplacedActivity> Only(Misplacement misplacement) => new MisplacedActivity[] { new(activity, misplacement) };
    }

    // A Catch or Finally around Reparo Activities is the author's own handler, which runs once Reparo is done with the
    // failure, so its UiPath activities stay as they are.
    private static IEnumerable<MisplacedActivity> MisplacedInHandler(Activity activity) => activity switch
    {
        ReparoBlock => Nothing(),
        _ when !BlockTree.BlocksIn(activity).Any() => Nothing(),
        _ when activity.Branches() => new MisplacedActivity[] { new(activity, Misplacement.ControlFlow) },
        _ => activity.Steps().SelectMany(MisplacedInHandler),
    };

    private static IEnumerable<Activity> UiPathJumpsIn(Activity activity) =>
        activity is ReparoBlock || activity.Role() == UiPathActivityRole.Loop ? Array.Empty<Activity>()
        : activity.Role() == UiPathActivityRole.Jump ? new[] { activity }
        : activity.Steps().SelectMany(UiPathJumpsIn);

    private static IEnumerable<Activity> StepsWithoutTheirSequence(Activity scope) =>
        scope.Steps().SelectMany(step => step is Sequence sequence ? sequence.Steps() : new[] { step });

    private static IEnumerable<MisplacedActivity> Nothing() => Array.Empty<MisplacedActivity>();
}
