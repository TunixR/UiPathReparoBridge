using System.Globalization;
using System.Reflection;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

// UiPath gives a password field's text in clear: a desktop one says it is protected, a web one that its type is
// password. An element whose state can't be read might be one, so its text is never read.
internal static class ElementState
{
    private const string SelectorType = "UiPath.Core.Selector";
    private static readonly TimeSpan LookupLimit = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// What the element <paramref name="activity"/> acts on shows: the element it acted on, else the one its selector
    /// finds, or *** for a password field. Null when it can't be found or read.
    /// </summary>
    public static string? Read(LiveUiPathActivity activity)
    {
        if ((activity.Element ?? Find(activity)) is not { } element || Attribute(element, "aastate") is not string states)
        {
            return null;
        }

        var password = states.Split(',').Any(state => state.Trim() == "protected")
            || string.Equals(Attribute(element, "type") as string, "password", StringComparison.OrdinalIgnoreCase);
        return password ? UiPathActivities.Masked : Attribute(element, "text") is { } text ? Convert.ToString(text, CultureInfo.InvariantCulture) : null;
    }

    private static object? Find(LiveUiPathActivity activity)
    {
        if (activity.SearchSelector is not { } selector || activity.ElementType is not { } elementType || elementType.Assembly.GetType(SelectorType) is not { } selectorType)
        {
            return null;
        }

        return Activator.CreateInstance(elementType, Activator.CreateInstance(selectorType, selector), (int)LookupLimit.TotalMilliseconds);
    }

    private static object? Attribute(object element, string name)
    {
        try
        {
            return element.GetType().GetMethod("Get", new[] { typeof(string), typeof(bool) })?.Invoke(element, new object[] { name, true });
        }
        catch (TargetInvocationException)
        {
            // UiPath throws for an attribute the element doesn't have, such as a button's type.
            return null;
        }
    }
}
