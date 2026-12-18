using System.Activities;
using System.Reflection;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

/// <summary>
/// Reads the flag an Orchestrator Stop raises, which UiPath's Should Stop activity reads from the Executor's
/// <c>IWorkflowRuntime</c>. A run without one is never stopping.
/// </summary>
internal static class ShouldStop
{
    // It ships with the Executor, not in UiPath.Activities.Api.
    private const string WorkflowRuntime = "UiPath.Activities.Contracts.IWorkflowRuntime";
    private const string RobotSettings = "RobotSettings";
    private const string Flag = "ShouldStop";

    private static readonly MethodInfo GetExtension = typeof(ActivityContext).GetMethod(nameof(ActivityContext.GetExtension))!;

    public static JobStopping Of(ActivityContext context)
    {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(WorkflowRuntime)).FirstOrDefault(found => found is not null);
        var runtime = type is null ? null : GetExtension.MakeGenericMethod(type).Invoke(context, null);
        var settings = runtime is null ? null : type!.GetProperty(RobotSettings)?.GetValue(runtime);
        var flag = settings?.GetType().GetInterfaces().Select(contract => contract.GetProperty(Flag)).FirstOrDefault(found => found is not null);
        return flag is null ? () => false : () => (bool)flag.GetValue(settings)!;
    }
}
