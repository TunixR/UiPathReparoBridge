using System.Globalization;

namespace Reparo.UiPathBridge.Core;

public enum SettingSection
{
    Connection,
    RobotKey,
    Recovery,
}

public enum SettingEditor
{
    Text,
    Number,
    Choice,
}

public enum SettingSource
{
    Variable,
    Tab,
    Default,
}

/// <summary>A row of the settings table: where a setting is read, how the Reparo tab shows it, and what it accepts.</summary>
public abstract class Setting
{
    private protected Setting(
        string variable,
        SettingSection section,
        string name,
        string label,
        string description,
        SettingEditor editor,
        string fallback,
        string rule,
        IReadOnlyList<string> choices)
    {
        Variable = variable;
        Section = section;
        TabKey = $"Reparo.{section}.{name}";
        Label = label;
        Description = $"{description} {variable} overrides it.";
        Editor = editor;
        Fallback = fallback;
        Rule = rule;
        Choices = choices;
    }

    public string Variable { get; }

    public SettingSection Section { get; }

    public string TabKey { get; }

    public string Label { get; }

    public string Description { get; }

    public SettingEditor Editor { get; }

    public IReadOnlyList<string> Choices { get; }

    public string Fallback { get; }

    public string Rule { get; }

    /// <summary>The sentence the Reparo tab shows under a value it rejects, or null when it accepts it.</summary>
    public string? Problem(string text) => Accepts(text) ? null : $"{Label} must be {Rule}.";

    /// <summary>The run's Error for a value it can't use, naming the setting by where the value came from.</summary>
    public string Error(SettingSource source) => source switch
    {
        SettingSource.Variable => $"{Variable} must be {Rule}",
        SettingSource.Tab => $"the Reparo tab's {Label} must be {Rule}",
        SettingSource.Default => $"set {Variable} or the Reparo tab's {Label} to {Rule}",
    };

    public abstract bool Accepts(string text);
}

public sealed class Setting<T> : Setting
{
    private readonly Func<string, (bool Accepted, T Value)> parse;

    internal Setting(
        string variable,
        SettingSection section,
        string name,
        string label,
        string description,
        SettingEditor editor,
        string fallback,
        string rule,
        Func<string, (bool Accepted, T Value)> parse,
        IReadOnlyList<string>? choices = null)
        : base(variable, section, name, label, description, editor, fallback, rule, choices ?? Array.Empty<string>())
    {
        this.parse = parse;
    }

    public override bool Accepts(string text) => parse(text).Accepted;

    public bool TryParse(string text, out T value)
    {
        (var accepted, value) = parse(text);
        return accepted;
    }
}

/// <summary>Every setting the Reparo tab holds, in the tab's order. The Robot key isn't one: it is never in the tab.</summary>
public static class SettingsTable
{
    public const string RobotKeyVariable = "REPARO_ROBOT_KEY";

    public static Setting<Uri> BaseUrl { get; } = new(
        "REPARO_BASE_URL",
        SettingSection.Connection,
        "BaseUrl",
        "Base URL",
        "Required. Reparo's address, such as https://reparo.example.com.",
        SettingEditor.Text,
        fallback: "",
        "an http:// or https:// URL",
        text => Uri.TryCreate(text, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
            ? (true, url)
            : (false, null!));

    public static Setting<int> ConnectAttempts { get; } = new(
        "REPARO_CONNECT_ATTEMPTS",
        SettingSection.Connection,
        "ConnectAttempts",
        "Connect attempts",
        "How many times a run tries to reach Reparo before it gives up the Recovery.",
        SettingEditor.Number,
        fallback: "3",
        "a whole number, at least 1",
        text => Whole(text) is { } attempts ? (true, attempts) : (false, 0));

    public static Setting<TimeSpan> SilenceTimeout { get; } = new(
        "REPARO_SILENCE_TIMEOUT",
        SettingSection.Connection,
        "SilenceTimeoutSeconds",
        "Silence timeout (seconds)",
        "How long Reparo may stay silent during a Recovery before the run gives it up.",
        SettingEditor.Number,
        fallback: "120",
        "a whole number of seconds, at least 1",
        text => Whole(text) is { } seconds ? (true, TimeSpan.FromSeconds(seconds)) : (false, default));

    public static Setting<TimeSpan?> RecoveryDeadline { get; } = new(
        "REPARO_RECOVERY_DEADLINE",
        SettingSection.Connection,
        "RecoveryDeadlineSeconds",
        "Recovery deadline (seconds)",
        "The longest a Recovery may take. Blank: no deadline.",
        SettingEditor.Text,
        fallback: "",
        "a whole number of seconds, at least 1, or blank",
        text => text.Length == 0 ? (true, null) : Whole(text) is { } seconds ? (true, TimeSpan.FromSeconds(seconds)) : (false, null));

    public static Setting<Guid?> EvalAgentId { get; } = new(
        "REPARO_EVAL_AGENT_ID",
        SettingSection.Connection,
        "EvalAgentId",
        "Eval agent id",
        "Eval mode, only for Reparo's own evaluation: every Recovery is run by this GUI agent, to judge it. Blank: Reparo's own agents.",
        SettingEditor.Text,
        fallback: "",
        "a UUID, or blank",
        text => text.Length == 0 ? (true, null) : Guid.TryParse(text, out var agent) ? (true, agent) : (false, null));

    public static Setting<string?> RobotKeyAsset { get; } = new(
        "REPARO_ROBOT_KEY_ASSET",
        SettingSection.RobotKey,
        "Asset",
        "Credential asset",
        "The name of the Orchestrator Credential asset whose password is the Robot key. Blank: the Robot machine's REPARO_ROBOT_KEY.",
        SettingEditor.Text,
        fallback: "",
        "a name with no spaces around it",
        text => text.Length == 0 ? (true, null) : text.Trim() == text ? (true, text) : (false, null));

    public static Setting<string?> RobotKeyAssetFolder { get; } = new(
        "REPARO_ROBOT_KEY_ASSET_FOLDER",
        SettingSection.RobotKey,
        "AssetFolder",
        "Asset folder",
        "The Credential asset's Orchestrator folder, such as Shared/Finance. Blank: the job's folder. A run from Studio has none, so set it for those.",
        SettingEditor.Text,
        fallback: "",
        "a folder path",
        text => (true, text.Length == 0 ? null : text));

    public static Setting<ModelFormat> ModelFormat { get; } = Choice(
        "REPARO_MODEL_FORMAT",
        "ModelFormat",
        "Process model format",
        "What Reparo gets as the Process model: xaml sends the workflow file; bpmn and compact are built from the Reparo blocks.",
        ("xaml", Core.ModelFormat.Xaml),
        ("bpmn", Core.ModelFormat.Bpmn),
        ("compact", Core.ModelFormat.Compact));

    public static Setting<TypeMethod> TypeMethod { get; } = Choice(
        "REPARO_TYPE_METHOD",
        "TypeMethod",
        "Type method",
        "How Reparo types text: keys presses real keys, unicode sends Unicode characters, paste goes through the clipboard (for Citrix and input method editors).",
        ("keys", Core.TypeMethod.Keys),
        ("unicode", Core.TypeMethod.Unicode),
        ("paste", Core.TypeMethod.Paste));

    public static IReadOnlyList<Setting> Tab { get; } = new Setting[]
    {
        BaseUrl, ConnectAttempts, SilenceTimeout, RecoveryDeadline, EvalAgentId, RobotKeyAsset, RobotKeyAssetFolder, ModelFormat, TypeMethod,
    };

    private static int? Whole(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 ? number : null;

    // The first option is the default.
    private static Setting<T> Choice<T>(string variable, string name, string label, string description, params (string Text, T Value)[] options)
        where T : struct
    {
        var texts = options.Select(option => option.Text).ToArray();
        return new(
            variable,
            SettingSection.Recovery,
            name,
            label,
            description,
            SettingEditor.Choice,
            fallback: texts[0],
            $"one of {string.Join(", ", texts)}",
            text => options.Where(option => option.Text == text).Select(option => (true, option.Value)).FirstOrDefault(),
            texts);
    }
}
