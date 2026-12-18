using System.Diagnostics;
using System.Net;
using System.Security;

namespace Reparo.UiPathBridge.Core;

public abstract record RobotKeySource;

public sealed record RobotKeyAsset(string Name, string? Folder) : RobotKeySource;

public sealed record RobotKeyFromVariable(SecureString Key) : RobotKeySource;

public sealed record Settings(Uri BaseUrl, RobotKeySource RobotKey, RecoveryLimits Limits, TypeMethod TypeMethod, ModelFormat ModelFormat, Guid? EvalAgentId)
{
    private const string NothingGoesToReparo = "[Reparo.run] No failure will go to Reparo: ";

    /// <summary>
    /// Reads each setting from its variable, else from the Reparo tab, else its default. Returns null after one Error for each
    /// setting that is missing or malformed, naming it but never its value.
    /// </summary>
    public static Settings? Read(Func<string, string?> variable, Func<string, string?> tab, Action<TraceEventType, string> log)
    {
        var good = true;
        var baseUrl = Value(SettingsTable.BaseUrl);
        var limits = new RecoveryLimits(Value(SettingsTable.ConnectAttempts), Value(SettingsTable.SilenceTimeout), Value(SettingsTable.RecoveryDeadline));
        var assetAccepted = Accepted(SettingsTable.RobotKeyAsset, out var asset);
        var assetFolder = Value(SettingsTable.RobotKeyAssetFolder);
        var modelFormat = Value(SettingsTable.ModelFormat);
        var typeMethod = Value(SettingsTable.TypeMethod);
        var evalAgentId = Value(SettingsTable.EvalAgentId);

        // A malformed asset name is its own Error, not a reason to look for the variable.
        var robotKey = !assetAccepted ? null : asset is null ? KeyFromVariable() : new RobotKeyAsset(asset, assetFolder);
        return good && robotKey is not null ? new(baseUrl, robotKey, limits, typeMethod, modelFormat, evalAgentId) : null;

        T Value<T>(Setting<T> setting)
        {
            Accepted(setting, out var value);
            return value;
        }

        bool Accepted<T>(Setting<T> setting, out T value)
        {
            var (text, source) = variable(setting.Variable) is { Length: > 0 } set
                ? (set, SettingSource.Variable)
                : tab(setting.TabKey) is { Length: > 0 } tabbed
                    ? (tabbed, SettingSource.Tab)
                    : (setting.Fallback, SettingSource.Default);
            if (setting.TryParse(text, out value))
            {
                return true;
            }

            good = false;
            log(TraceEventType.Error, NothingGoesToReparo + setting.Error(source));
            return false;
        }

        RobotKeySource? KeyFromVariable()
        {
            var key = variable(SettingsTable.RobotKeyVariable);
            if (string.IsNullOrWhiteSpace(key))
            {
                log(
                    TraceEventType.Error,
                    $"{NothingGoesToReparo}no Robot key: name a Credential asset in {SettingsTable.RobotKeyAsset.Variable} or the Reparo tab, or set {SettingsTable.RobotKeyVariable}");
                return null;
            }

            var secure = new NetworkCredential("", key).SecurePassword;
            secure.MakeReadOnly();
            return new RobotKeyFromVariable(secure);
        }
    }

    public static void UnreadableAsset(Action<TraceEventType, string> log, string why) =>
        log(TraceEventType.Error, $"{NothingGoesToReparo}the Credential asset named for the Robot key can't be read: {why}");

    public IRecoveryClient Client(SecureString robotKey) => new RecoveryClient(BaseUrl, robotKey, Limits, EvalAgentId);
}
