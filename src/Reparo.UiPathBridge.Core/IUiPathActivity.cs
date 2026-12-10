namespace Reparo.UiPathBridge.Core;

public interface IUiPathActivity
{
    string TypeName { get; }

    UiTarget? Target { get; }

    bool HasOutput { get; }

    /// <summary>The property's value as text, or an expression's own text when its value isn't known. Null when it isn't set.</summary>
    string? TextOf(string name);

    /// <summary>Whether the property has a value, also one that is never read as text, such as a secure string.</summary>
    bool IsSet(string name);
}
