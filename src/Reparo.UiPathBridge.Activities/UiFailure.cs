namespace Reparo.UiPathBridge.Activities;

internal static class UiFailure
{
    public static bool Is(Exception exception)
    {
        for (var type = exception.GetType(); type is not null; type = type.BaseType)
        {
            if (type.FullName == "UiPath.Core.CoreAPIException" || type.Namespace == "UiPath.UIAutomationNext.Exceptions")
            {
                return true;
            }
        }

        return false;
    }
}
