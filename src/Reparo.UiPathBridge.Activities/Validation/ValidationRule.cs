using System.Activities;

namespace Reparo.UiPathBridge.Activities;

internal enum Severity
{
    Error,
    Warning,
}

/// <summary>One mistake Studio marks. Its code is in the guide's messages page, and is never reused or given another number.</summary>
internal sealed record ValidationRule(string Code, Severity Severity, Func<PlacedBlock, IEnumerable<Problem>> Check)
{
    public static ValidationRule Error<T>(string code, Func<T, PlacedBlock, IEnumerable<Problem>> check)
        where T : ReparoBlock => For(code, Severity.Error, check);

    public static ValidationRule Warning<T>(string code, Func<T, PlacedBlock, IEnumerable<Problem>> check)
        where T : ReparoBlock => For(code, Severity.Warning, check);

    private static ValidationRule For<T>(string code, Severity severity, Func<T, PlacedBlock, IEnumerable<Problem>> check)
        where T : ReparoBlock => new(code, severity, placed => placed.Block is T block ? check(block, placed) : Array.Empty<Problem>());
}

internal sealed record Problem(string Message, string? Property = null)
{
    public static IEnumerable<Problem> When(bool wrong, string message, string? property = null) =>
        wrong ? new[] { new Problem(message, property) } : Array.Empty<Problem>();

    public static string Name(Activity activity) => $"'{activity.DisplayName}'";
}
