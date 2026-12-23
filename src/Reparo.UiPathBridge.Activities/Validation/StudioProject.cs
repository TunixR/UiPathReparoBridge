using UiPath.Studio.Activities.Api;

namespace Reparo.UiPathBridge.Activities;

// Studio gives it here once, because a validation constraint has no way to ask for it.
public sealed class StudioProject : IRegisterWorkflowDesignApi
{
    private static IWorkflowDesignApi? studio;

    internal static string? Directory => studio?.ProjectPropertiesService?.GetProjectDirectory() is { Length: > 0 } directory ? directory : null;

    public void Initialize(IWorkflowDesignApi api) => studio = api;
}
