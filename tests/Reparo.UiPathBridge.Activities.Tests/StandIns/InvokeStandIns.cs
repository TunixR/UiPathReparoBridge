using System.Activities;
using System.Activities.Expressions;
using Reparo.UiPathBridge.Activities.Tests;
using UiPath.Activities.Contracts;

// UiPath's Invoke Workflow File, from UiPath.System.Activities, with the members the Bridge reads by name. As the Robot
// was seen to do: the file is a run of its own that shares only the cross-workflow properties, a failure leaves a normal
// invoke as the same object, and an Isolated one as a ChildWorkflowException without its Data.
namespace UiPath.Core.Activities
{
    internal sealed class InvokeWorkflowFile : NativeActivity
    {
        public InArgument<string> WorkflowFileName { get; set; } = new();

        public bool UnSafe { get; set; }

        public static InvokeWorkflowFile Of(string file, bool isolated = false) => new() { WorkflowFileName = new(new Literal<string>(file)), UnSafe = isolated };

        protected override bool CanInduceIdle => false;

        protected override void Execute(NativeActivityContext context)
        {
            var file = WorkflowFileName.Get(context);
            var reaching = ((WorkflowRuntime)context.GetExtension<IWorkflowRuntime>()).ReachingAnInvokedFile(context);
            try
            {
                context.GetExtension<InvokedFiles>()(file, reaching);
            }
            catch (Exception exception) when (UnSafe)
            {
                throw new ChildWorkflowException(exception);
            }
        }
    }
}

namespace Reparo.UiPathBridge.Activities.Tests
{
    internal delegate void InvokedFiles(string file, Dictionary<string, object> fromTheInvoker);
}
