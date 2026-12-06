using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public sealed record Settings(Uri BaseUrl, string RobotKey, TypeMethod TypeMethod)
{
    /// <summary>The settings, or null after one Error for each that is missing or malformed, naming it but never its value.</summary>
    public static Settings? Read(Func<string, string?> read, Action<TraceEventType, string> log)
    {
        void Missing(string why) => log(TraceEventType.Error, $"[Reparo.run] No failure will go to Reparo: {why}");

        var hasUrl = Uri.TryCreate(read("REPARO_BASE_URL"), UriKind.Absolute, out var url)
            && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);
        if (!hasUrl)
        {
            Missing("REPARO_BASE_URL must be an http:// or https:// URL");
        }

        var key = read("REPARO_ROBOT_KEY");
        var hasKey = !string.IsNullOrWhiteSpace(key);
        if (!hasKey)
        {
            Missing("REPARO_ROBOT_KEY is not set");
        }

        var typeMethod = TypeMethodOf(read("REPARO_TYPE_METHOD"));
        if (typeMethod is null)
        {
            Missing("REPARO_TYPE_METHOD must be keys, unicode or paste");
        }

        return hasUrl && hasKey && typeMethod is { } method ? new(url!, key!, method) : null;
    }

    public IRecoveryClient Client() => new RecoveryClient(BaseUrl, RobotKey, RecoveryLimits.Default);

    private static TypeMethod? TypeMethodOf(string? text) => string.IsNullOrEmpty(text) ? TypeMethod.Keys : text switch
    {
        "keys" => TypeMethod.Keys,
        "unicode" => TypeMethod.Unicode,
        "paste" => TypeMethod.Paste,
        _ => null,
    };
}
