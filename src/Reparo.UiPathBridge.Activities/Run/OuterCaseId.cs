using System.Activities;

namespace Reparo.UiPathBridge.Activities;

/// <summary>
/// The case id a run gives the runs of the files it invokes, through the Executor's <c>ICrossWorkflowProperties</c>,
/// which reach a file at any depth and in an Isolated invoke's own process.
/// </summary>
internal static class OuterCaseId
{
    private const string CrossWorkflowProperties = "CrossWorkflowProperties";
    private const string Name = "Reparo.CaseId";

    public static string? Of(NativeActivityContext context) =>
        Call(context, "Get", new[] { typeof(ActivityContext), typeof(string) }, context, Name) as string;

    public static void Share(NativeActivityContext context, string caseId) =>
        Call(context, "Add", new[] { typeof(NativeActivityContext), typeof(string), typeof(object) }, context, Name, caseId);

    private static object? Call(NativeActivityContext context, string method, Type[] parameters, params object[] arguments)
    {
        var properties = WorkflowRuntimeByName.Read(context, CrossWorkflowProperties);
        return properties?.GetType().GetInterfaces()
            .Select(contract => contract.GetMethod(method, parameters))
            .FirstOrDefault(found => found is not null)
            ?.Invoke(properties, arguments);
    }
}
