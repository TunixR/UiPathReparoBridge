namespace Reparo.UiPathBridge.Activities;

internal static class Failure
{
    public static bool IsUi(Exception exception) =>
        HasType(exception, type => type.FullName == "UiPath.Core.CoreAPIException" || type.Namespace == "UiPath.UIAutomationNext.Exceptions");

    public static bool IsBusinessException(Exception exception) =>
        HasType(exception, type => type.FullName == "UiPath.Core.Activities.BusinessRuleException");

    private static bool HasType(Exception exception, Func<Type, bool> matches)
    {
        for (var type = exception.GetType(); type is not null; type = type.BaseType)
        {
            if (matches(type))
            {
                return true;
            }
        }

        return false;
    }
}
