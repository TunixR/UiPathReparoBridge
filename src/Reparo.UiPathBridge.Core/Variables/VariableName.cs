using System.Text.RegularExpressions;

namespace Reparo.UiPathBridge.Core;

/// <summary>A Variable's name, as the author's expressions use it.</summary>
public sealed class VariableName
{
    // Group "text" holds a string literal, which names no Variable. An interpolated one may.
    private const string Text = @"(?<text>(?<!\$)""(?:[^""]|"""")*"")";

    private readonly Regex use;

    // VB ignores the case of a name.
    public VariableName(string name, bool ignoreCase = true) =>
        use = new($@"{Text}|(?<![\w.]){Regex.Escape(name)}(?!\w)", ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None);

    public bool IsIn(string expression) => use.Matches(expression).Any(match => !match.Groups["text"].Success);

    internal string Renamed(string expression, string name) =>
        use.Replace(expression, match => match.Groups["text"].Success ? match.Value : name);
}
