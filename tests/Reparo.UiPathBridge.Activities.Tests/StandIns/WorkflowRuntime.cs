// UiPath's IWorkflowRuntime, which ships with the Executor, with the one flag the Bridge reads by name: the one UiPath's
// Should Stop activity reads.
namespace UiPath.Activities.Contracts
{
    public interface IRobotSettings
    {
        bool ShouldStop { get; }
    }

    public interface IWorkflowRuntime
    {
        IRobotSettings RobotSettings { get; }
    }
}

namespace Reparo.UiPathBridge.Activities.Tests
{
    using UiPath.Activities.Contracts;

    internal sealed class WorkflowRuntime : IWorkflowRuntime, IRobotSettings
    {
        public volatile bool Stop;

        public IRobotSettings RobotSettings => this;

        public bool ShouldStop => Stop;
    }
}
