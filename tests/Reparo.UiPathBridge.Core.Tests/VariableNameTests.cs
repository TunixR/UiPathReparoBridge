namespace Reparo.UiPathBridge.Core.Tests;

public class VariableNameTests
{
    public static TheoryData<string, string, string> InVisualBasic => new()
    {
        { "Text & rows.text & \"text\" & texts", "raw & rows.text & \"text\" & texts", "a member, a literal and a longer name are others" },
        { "$\"text {text} {{text}}\"", "$\"text {raw} {{text}}\"", "only a hole of an interpolated text" },
        { "$\"{request}: \" & text & \" euros\"", "$\"{request}: \" & raw & \" euros\"", "after an interpolated text" },
        { "$\"\"\"{If(text = \"}\", \"text\", text)}\"\"\" & text", "$\"\"\"{If(raw = \"}\", \"text\", raw)}\"\"\" & raw", "literals in a hole" },
        { "$\"{String.Join(text, {text})}\"", "$\"{String.Join(raw, {raw})}\"", "braces in a hole" },
        { "\"C:\\\" & text", "\"C:\\\" & raw", "a backslash is only a character" },
    };

    public static TheoryData<string, string, string> InCSharp => new()
    {
        { "Text + text", "Text + raw", "another case is another name" },
        { "\"a \\\" \" + text + \"text\"", "\"a \\\" \" + raw + \"text\"", "an escaped quote" },
        { "@\"C:\\\" + text + \"text\"", "@\"C:\\\" + raw + \"text\"", "a verbatim literal" },
        { "$@\"{text}\\\" + text + \"text\"", "$@\"{raw}\\\" + raw + \"text\"", "a verbatim interpolated text" },
        { "$\"\\\"{text}\" + text", "$\"\\\"{raw}\" + raw", "an escaped quote in an interpolated text" },
        { "line.Split('\"')[0] + text + \"text\"", "line.Split('\"')[0] + raw + \"text\"", "a quote as a char" },
    };

    [Theory]
    [MemberData(nameof(InVisualBasic))]
    public void AVariableIsRenamedOnlyWhereVisualBasicUsesIt(string expression, string renamed, string why) => Assert.True(renamed == Renamed(expression, isCSharp: false), why);

    [Theory]
    [MemberData(nameof(InCSharp))]
    public void AVariableIsRenamedOnlyWhereCSharpUsesIt(string expression, string renamed, string why) => Assert.True(renamed == Renamed(expression, isCSharp: true), why);

    [Theory]
    [InlineData("$\"{request}: \" & text & \" euros\"", true)]
    [InlineData("$\"{text}\"", true)]
    [InlineData("$\"text {request} text\"", false)]
    public void AnExpressionWithAnInterpolatedTextUsesOnlyWhatIsOutsideIt(string expression, bool isUsed) => Assert.Equal(isUsed, new VariableName("text").IsIn(expression));

    private static string Renamed(string expression, bool isCSharp) => new VariableName("text", isCSharp).Renamed(expression, "raw");
}
