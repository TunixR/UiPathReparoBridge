using System.Activities;
using System.Reflection;

namespace Reparo.UiPathBridge.Activities;

/// <summary>The Executor's <c>IWorkflowRuntime</c>, read by name. Every read of a run without one gives null.</summary>
internal static class WorkflowRuntimeByName
{
    // It ships with the Executor, not in UiPath.Activities.Api.
    private const string Contract = "UiPath.Activities.Contracts.IWorkflowRuntime";

    private static readonly MethodInfo GetExtension = typeof(ActivityContext).GetMethod(nameof(ActivityContext.GetExtension))!;

    public static object? Read(ActivityContext context, string property)
    {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(Contract)).FirstOrDefault(found => found is not null);
        var runtime = type is null ? null : GetExtension.MakeGenericMethod(type).Invoke(context, null);
        return runtime is null ? null : type!.GetProperty(property)?.GetValue(runtime);
    }
}
