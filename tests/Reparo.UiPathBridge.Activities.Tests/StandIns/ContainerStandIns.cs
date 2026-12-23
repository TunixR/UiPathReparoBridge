using System.Activities;
using System.Activities.Statements;
using System.Drawing;

// The UiPath activities that hold others, with the properties that hold them, as the reflection dump of
// UiPath.System.Activities 26.10 and UiPath.UIAutomation.Activities 25.10 shows them.
namespace UiPath.Core.Activities
{
    internal abstract class NeverRun : NativeActivity
    {
        protected override void Execute(NativeActivityContext context) => throw new NotSupportedException();
    }

    internal sealed class Break : NeverRun
    {
    }

    internal sealed class Continue : NeverRun
    {
    }

    internal sealed class Comment : NeverRun
    {
    }

    // UiPath's own doesn't run its Body, nor declare it to Workflow.
    internal sealed class CommentOut : NativeActivity
    {
        public Activity? Body { get; set; }

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
        }

        protected override void Execute(NativeActivityContext context)
        {
        }
    }

    internal sealed class RetryScope : NativeActivity
    {
        public ActivityDelegate? ActivityBody { get; set; }

        public ActivityFunc<bool>? Condition { get; set; }

        public static RetryScope Of(Activity body, Activity<bool>? until = null) =>
            new() { ActivityBody = new ActivityAction { Handler = body }, Condition = until is null ? null : new() { Handler = until } };

        protected override void Execute(NativeActivityContext context) => context.ScheduleDelegate(ActivityBody, new Dictionary<string, object>(), Check);

        private void Check(NativeActivityContext context, ActivityInstance ended, IDictionary<string, object> outputs)
        {
            if (Condition is not null)
            {
                context.ScheduleFunc(Condition, RetryUnless);
            }
        }

        private void RetryUnless(NativeActivityContext context, ActivityInstance ended, bool done)
        {
            if (!done)
            {
                Execute(context);
            }
        }
    }

    internal sealed class ForEach<T> : NeverRun
    {
        public ActivityAction<T>? Body { get; set; }
    }

    internal sealed class IfElseIfV2 : NeverRun
    {
        public Activity? Then { get; set; }

        public Activity? Else { get; set; }
    }

    internal sealed class MultipleAssign : NeverRun
    {
        public List<AssignOperation> AssignOperations { get; } = new();
    }

    internal sealed class AssignOperation : NeverRun
    {
        public OutArgument<object>? To { get; set; }

        public InArgument<object>? Value { get; set; }
    }

    internal sealed class AnchorBase : NeverRun
    {
        public ActivityAction? Action { get; set; }

        public Activity? AnchorProvider { get; set; }
    }

    internal sealed class GetOCRText : NeverRun
    {
        public Target? Target { get; set; }

        public OutArgument<string>? Text { get; set; }

        public ActivityFunc<Image, string>? OCREngine { get; set; }
    }

    internal sealed class TimeoutScope : NeverRun
    {
        public Activity? Body { get; set; }
    }
}

namespace UiPath.UIAutomationNext.Activities
{
    internal sealed class NApplicationCard : UiPath.Core.Activities.NeverRun
    {
        public ActivityAction<object>? Body { get; set; }

        public static NApplicationCard Around(params Activity[] inside)
        {
            var steps = new Sequence();
            foreach (var step in inside)
            {
                steps.Activities.Add(step);
            }

            return new() { DisplayName = "Use Spending", Body = new() { Handler = steps } };
        }
    }
}
