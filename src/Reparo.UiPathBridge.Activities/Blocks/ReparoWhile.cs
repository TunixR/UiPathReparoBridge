using System.Activities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Markup;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoWhileDesigner))]
[DisplayName("Reparo While")]
[Description("Runs the blocks inside again while a condition is True.")]
[ContentProperty(nameof(Body))]
public sealed class ReparoWhile : ReparoBlock
{
    private readonly Variable<int> pass = new();
    private readonly Variable<bool> conditionHolds = new();
    private readonly Variable<bool> checkingEntry = new();

    [Category("Reparo")]
    public Activity<bool>? Condition { get; set; }

    [Category("Reparo")]
    [Description("Whether the condition is checked before each pass, or after it. After it, the loop runs at least once.")]
    public bool CheckFirst { get; set; } = true;

    [Browsable(false)]
    public Collection<Activity> Body { get; } = new();

    internal override Shape Shape => CheckFirst ? Shape.While : Shape.DoWhile;

    internal override IReadOnlyList<BlockArm> Arms => new BlockArm[] { new(Body) };

    internal override (string Property, Activity? Expression)? DecidedBy => (nameof(Condition), Condition);

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        metadata.AddImplementationVariable(pass);
        metadata.AddImplementationVariable(conditionHolds);
        metadata.AddImplementationVariable(checkingEntry);
    }

    private protected override Activity? FirstChild(NativeActivityContext context)
    {
        pass.Set(context, -1);
        return CheckFirst ? Check() : StartPass(context, 0);
    }

    private protected override Activity? ArmEnded(NativeActivityContext context) => Check();

    private protected override Activity? ChildAfter(NativeActivityContext context, Activity ended)
    {
        if (ended != Condition)
        {
            return base.ChildAfter(context, ended);
        }

        return conditionHolds.Get(context) ? StartPass(context, pass.Get(context) + 1) : null;
    }

    // Run asks again once the check that leads into the pass has run, and the answer is the same.
    private protected override Activity? Enter(NativeActivityContext context, NextStep step)
    {
        var checks = CheckFirst || step.Pass > 0;
        if (checks && !checkingEntry.Get(context))
        {
            checkingEntry.Set(context, true);
            return Check();
        }

        checkingEntry.Set(context, false);
        StartPass(context, step.Pass, conditionPicksIt: !checks || conditionHolds.Get(context));
        return base.Enter(context, step);
    }

    private protected override void Schedule(NativeActivityContext context, Activity child)
    {
        if (child == Condition)
        {
            context.ScheduleActivity(Condition, Checked, ChildFaulted);
        }
        else
        {
            base.Schedule(context, child);
        }
    }

    private protected override void Completing(NativeActivityContext context)
    {
        var (run, ids, _) = CurrentRun.Of(context);
        run.LeaveLoop(ids.Of(this));
    }

    private Activity<bool> Check() =>
        Condition ?? throw new ProcessBugException($"Reparo While '{DisplayName}' has no Condition.");

    private void Checked(NativeActivityContext context, ActivityInstance check, bool holds)
    {
        conditionHolds.Set(context, holds);
        ChildEnded(context, check);
    }

    private Activity? StartPass(NativeActivityContext context, int next, bool conditionPicksIt = true)
    {
        var (run, ids, _) = CurrentRun.Of(context);
        pass.Set(context, next);
        run.EnterPass(ids.Of(this), next, conditionPicksIt);
        return Body.FirstOrDefault();
    }
}
