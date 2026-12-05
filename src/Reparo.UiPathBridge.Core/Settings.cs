using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public static class Settings
{
    public static IRecoveryClient? ClientFrom(Func<string, string?> read, Action<TraceEventType, string> log)
    {
        var hasUrl = Uri.TryCreate(read("REPARO_BASE_URL"), UriKind.Absolute, out var url)
            && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);
        if (!hasUrl)
        {
            log(TraceEventType.Error, "[Reparo.run] No failure will go to Reparo: REPARO_BASE_URL must be an http:// or https:// URL");
        }

        var key = read("REPARO_ROBOT_KEY");
        var hasKey = !string.IsNullOrWhiteSpace(key);
        if (!hasKey)
        {
            log(TraceEventType.Error, "[Reparo.run] No failure will go to Reparo: REPARO_ROBOT_KEY is not set");
        }

        return hasUrl && hasKey ? new RecoveryClient(url!, key!, RecoveryLimits.Default) : null;
    }
}
