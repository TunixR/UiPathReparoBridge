using System.Activities;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public abstract class ReparoBlock : NativeActivity
{
    internal abstract Shape Shape { get; }

    internal abstract IReadOnlyList<IEnumerable<Activity>> Arms { get; }

    protected override void Execute(NativeActivityContext context) => Schedule(context, ChildAfter(null));

    private protected abstract Activity? ChildAfter(Activity? ended);

    private void Schedule(NativeActivityContext context, Activity? child)
    {
        if (child is not null)
        {
            // UiPath calls the Global Exception Handler at every level scheduled without a fault callback, and a Retry
            // there would run a block again behind the Bridge's back.
            context.ScheduleActivity(child, ChildEnded, PassThrough);
        }
    }

    private void ChildEnded(NativeActivityContext context, ActivityInstance child) =>
        Schedule(context, ChildAfter(child.Activity));

    private static void PassThrough(NativeActivityFaultContext context, Exception exception, ActivityInstance from)
    {
    }
}
