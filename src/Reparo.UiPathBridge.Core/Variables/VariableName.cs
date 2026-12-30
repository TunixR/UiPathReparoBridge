using System.Text.RegularExpressions;

namespace Reparo.UiPathBridge.Core;

/// <summary>A Variable's name, as the author's expressions use it.</summary>
public sealed class VariableName
{
    private const string Doubled = @"""(?:[^""]|"""")*""";
    private const string Escaped = @"""(?:[^""\\]|\\.)*""";
    private const string Character = @"'(?:[^'\\]|\\.[^']*)'";
    private const string CSharpLiteral = $"@{Doubled}|{Escaped}|{Character}";

    private static readonly string VisualBasicText = $"{Interpolated(@"\$", @"[^""{]|""""", $"{Doubled}|'")}|{Doubled}";
    private static readonly string CSharpText =
        $"{Interpolated(@"(?:\$@|@\$)", @"[^""{]|""""", CSharpLiteral)}|{Interpolated(@"\$", @"[^""\\{]|\\.", CSharpLiteral)}|{CSharpLiteral}";

    private readonly Regex use;

    public VariableName(string name, bool isCSharp = false) =>
        use = new(
            $@"{(isCSharp ? CSharpText : VisualBasicText)}|(?<name>(?<![\w.]){Regex.Escape(name)}(?!\w))",
            isCSharp ? RegexOptions.None : RegexOptions.IgnoreCase);

    public bool IsIn(string expression) =>
        use.Matches(expression).Any(match => match.Groups["name"].Success || match.Groups["hole"].Captures.Any(hole => IsIn(hole.Value)));

    public string Renamed(string expression, string name) =>
        use.Replace(expression, match => match.Groups["name"].Success ? name : match.Groups["hole"].Captures.Reverse().Aggregate(
            match.Value,
            (text, hole) => text[..(hole.Index - match.Index)] + Renamed(hole.Value, name) + text[(hole.Index - match.Index + hole.Length)..]));

    // A literal names no Variable, but the holes of an interpolated one may. A hole may have braces and literals of its own.
    private static string Interpolated(string start, string character, string literal) =>
        $@"{start}""(?:{character}|\{{\{{|\{{(?<hole>(?:[^{{}}""']|{literal}|(?<open>\{{)|(?<-open>\}}))*(?(open)(?!)))\}})*""";
}
