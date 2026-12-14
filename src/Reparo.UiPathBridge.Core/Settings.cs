using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

public sealed record Settings(Uri BaseUrl, string RobotKey, TypeMethod TypeMethod, ModelFormat ModelFormat)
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

        var typeMethod = Choice("REPARO_TYPE_METHOD", ("keys", TypeMethod.Keys), ("unicode", TypeMethod.Unicode), ("paste", TypeMethod.Paste));
        var modelFormat = Choice("REPARO_MODEL_FORMAT", ("xaml", ModelFormat.Xaml), ("bpmn", ModelFormat.Bpmn), ("compact", ModelFormat.Compact));

        return hasUrl && hasKey && typeMethod is { } method && modelFormat is { } format ? new(url!, key!, method, format) : null;

        // The first option is the default.
        T? Choice<T>(string name, params (string Text, T Value)[] options)
            where T : struct
        {
            var text = read(name);
            if (string.IsNullOrEmpty(text))
            {
                return options[0].Value;
            }

            foreach (var option in options)
            {
                if (option.Text == text)
                {
                    return option.Value;
                }
            }

            Missing($"{name} must be one of {string.Join(", ", options.Select(option => option.Text))}");
            return null;
        }
    }

    public IRecoveryClient Client() => new RecoveryClient(BaseUrl, RobotKey, RecoveryLimits.Default);
}
