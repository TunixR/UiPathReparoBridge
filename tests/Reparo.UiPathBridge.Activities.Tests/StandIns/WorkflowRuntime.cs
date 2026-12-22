// UiPath's IWorkflowRuntime, which ships with the Executor, with what the Bridge reads by name: the flag UiPath's Should
// Stop activity reads, and the properties that reach the files a run invokes.
namespace UiPath.Activities.Contracts
{
    using System.Activities;

    internal interface IRobotSettings
    {
        bool ShouldStop { get; }
    }

    internal interface ICrossWorkflowProperties
    {
        void Add(NativeActivityContext context, string name, object value);

        void Add(Guid workflowInstanceId, string name, object value);

        object? Get(ActivityContext context, string name);

        object? Get(Guid workflowInstanceId, string name);
    }

    internal interface IWorkflowRuntime
    {
        IRobotSettings RobotSettings { get; }

        ICrossWorkflowProperties CrossWorkflowProperties { get; }
    }

    internal sealed class ChildWorkflowException : Exception
    {
        public ChildWorkflowException(Exception original)
            : base("stand-in", original.InnerException is { } inner ? new ChildWorkflowException(inner) : null) => Type = original.GetType().FullName!;

        public string Type { get; }
    }
}

namespace Reparo.UiPathBridge.Activities.Tests
{
    using System.Activities;
    using UiPath.Activities.Contracts;

    internal sealed class WorkflowRuntime : IWorkflowRuntime, IRobotSettings, ICrossWorkflowProperties
    {
        private const string Prefix = "cross-workflow:";

        public volatile bool Stop;

        public Dictionary<string, object> FromTheInvoker { get; init; } = new();

        public IRobotSettings RobotSettings => this;

        public ICrossWorkflowProperties CrossWorkflowProperties => this;

        public bool ShouldStop => Stop;

        public void Add(Guid workflowInstanceId, string name, object value) => throw new NotSupportedException();

        public void Add(NativeActivityContext context, string name, object value) => context.Properties.Add(Prefix + name, value);

        public object? Get(Guid workflowInstanceId, string name) => throw new NotSupportedException();

        public object? Get(ActivityContext context, string name) =>
            ((NativeActivityContext)context).Properties.Find(Prefix + name) ?? FromTheInvoker.GetValueOrDefault(name);

        public Dictionary<string, object> ReachingAnInvokedFile(NativeActivityContext context)
        {
            var reaching = new Dictionary<string, object>(FromTheInvoker);
            foreach (var (name, value) in context.Properties.Where(property => property.Key.StartsWith(Prefix, StringComparison.Ordinal)))
            {
                reaching[name[Prefix.Length..]] = value;
            }

            return reaching;
        }
    }
}
