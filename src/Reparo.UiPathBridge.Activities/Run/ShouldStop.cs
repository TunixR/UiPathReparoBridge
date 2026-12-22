using System.Activities;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

/// <summary>
/// Reads the flag an Orchestrator Stop raises, which UiPath's Should Stop activity reads from the Executor's
/// <c>IWorkflowRuntime</c>. A run without one is never stopping.
/// </summary>
internal static class ShouldStop
{
    private const string RobotSettings = "RobotSettings";
    private const string Flag = "ShouldStop";

    public static JobStopping Of(ActivityContext context)
    {
        var settings = WorkflowRuntimeByName.Read(context, RobotSettings);
        var flag = settings?.GetType().GetInterfaces().Select(contract => contract.GetProperty(Flag)).FirstOrDefault(found => found is not null);
        return flag is null ? () => false : () => (bool)flag.GetValue(settings)!;
    }
}
