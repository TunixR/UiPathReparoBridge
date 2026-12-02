// PROTOTYPE for ReparoHome#83: throwaway, never merged.
// The "Reparo" tab in Project Settings (decided in ReparoHome#77): its layout and validators.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UiPath.Studio.Activities.Api;
using UiPath.Studio.Activities.Api.Settings;

namespace Reparo.UiPathBridge
{
    public sealed class SettingsTab : IRegisterWorkflowDesignApi
    {
        public static readonly string Trace = @"C:\Users\reparo\UiPath\reparo\proto48\trace83.log";
        static void T(string s) { try { File.AppendAllText(Trace, $"{DateTime.Now:HH:mm:ss.fff} {s}{Environment.NewLine}"); } catch { } }

        public void Initialize(IWorkflowDesignApi api)
        {
            T($"Initialize; cwd={Environment.CurrentDirectory}");
            FindProjectDir(api);
            RetrofitCommand.Register(api, T); // ReparoHome#84
            if (!api.HasFeature(DesignFeatureKeys.Settings)) { T("no Settings feature"); return; }

            var tab = new SettingsCategory { Key = "Reparo", Header = "Reparo", Description = "Where this project's runs reach Reparo. A REPARO_* environment variable on the Robot's machine overrides each value." };
            api.Settings.AddCategory(tab);

            var conn = new SettingsSection { Key = "Reparo.Connection", Title = "Connection", Description = "Reparo's server, and how long a run waits for it.", IsExpanded = true };
            api.Settings.AddSection(tab, conn);
            api.Settings.AddSetting(conn, new SingleValueEditorDescription<string>
            {
                Key = "Reparo.Connection.BaseUrl", Label = "Base URL", DefaultValue = "",
                Description = "Required. Reparo's address, http:// or https://. REPARO_BASE_URL overrides it.",
                Validate = v => Uri.TryCreate(v ?? "", UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https") ? null : "Enter an http:// or https:// address.",
            });
            api.Settings.AddSetting(conn, Number("Reparo.Connection.ConnectAttempts", "Connect attempts", 3, 1, 20, "How many times a run tries to reach Reparo before it gives up the Recovery. REPARO_CONNECT_ATTEMPTS."));
            api.Settings.AddSetting(conn, Number("Reparo.Connection.SilenceTimeoutSeconds", "Silence timeout (seconds)", 120, 5, 3600, "How long Reparo may stay silent during a Recovery. REPARO_SILENCE_TIMEOUT."));
            api.Settings.AddSetting(conn, Number("Reparo.Connection.RecoveryDeadlineSeconds", "Recovery deadline (seconds)", 600, 30, 86400, "The longest a Recovery may take. REPARO_RECOVERY_DEADLINE."));

            var key = new SettingsSection { Key = "Reparo.RobotKey", Title = "Robot key", Description = "The key itself never goes here: the published package carries Project Settings in plain text. Name a Credential asset, or set REPARO_ROBOT_KEY on the Robot's machine.", IsExpanded = true };
            api.Settings.AddSection(tab, key);
            api.Settings.AddSetting(key, new SingleValueEditorDescription<string>
            {
                Key = "Reparo.RobotKey.Asset", Label = "Credential asset", DefaultValue = "",
                Description = "The name of the Orchestrator Credential asset whose password is the Robot key. Blank: REPARO_ROBOT_KEY.",
                Validate = v => v != null && v.Trim() != v ? "Remove the spaces around the asset's name." : null,
            });
            api.Settings.AddSetting(key, new SingleValueEditorDescription<string>
            {
                Key = "Reparo.RobotKey.AssetFolder", Label = "Asset folder", DefaultValue = "",
                Description = "The asset's Orchestrator folder, such as Shared/Finance. Blank: the job's folder. Set it for runs from Studio, which have none.",
            });

            var rec = new SettingsSection { Key = "Reparo.Recovery", Title = "Recovery", Description = "What the Bridge sends Reparo and how it acts on the screen.", IsExpanded = true };
            api.Settings.AddSection(tab, rec);
            api.Settings.AddSetting(rec, new SingleValueSelectorDescription
            {
                Key = "Reparo.Recovery.ModelFormat", Label = "Process model format", Values = new[] { "xaml", "bpmn", "compact" }, DefaultValue = "xaml",
                Description = "xaml sends the workflow file; bpmn and compact are built from the Reparo blocks. REPARO_MODEL_FORMAT.",
            });
            api.Settings.AddSetting(rec, new SingleValueSelectorDescription
            {
                Key = "Reparo.Recovery.TypeMethod", Label = "Type method", Values = new[] { "keys", "unicode", "paste" }, DefaultValue = "keys",
                Description = "How Reparo's agent types: keys (layout scan codes), unicode, or paste (Citrix, IME). REPARO_TYPE_METHOD.",
            });

            var eval = new SettingsSection { Key = "Reparo.Eval", Title = "Eval", Description = "Only to judge a GUI agent on a run. Leave it blank in production.", IsExpanded = false };
            api.Settings.AddSection(tab, eval);
            api.Settings.AddSetting(eval, new SingleValueEditorDescription<string>
            {
                Key = "Reparo.Eval.AgentId", Label = "Eval agent id", DefaultValue = "",
                Description = "A UUID. When set, every run is an eval of that agent. REPARO_EVAL_AGENT_ID.",
                Validate = v => string.IsNullOrWhiteSpace(v) || Guid.TryParseExact(v.Trim(), "D", out _) ? null : "Enter a UUID, such as 3f2504e0-4f89-41d3-9a0c-0305e82c3301, or leave it blank.",
            });
            T("tab added");
        }

        static SingleValueEditorDescription<int> Number(string key, string label, int dflt, int min, int max, string help) => new()
        {
            Key = key, Label = label, DefaultValue = dflt, Description = $"{help} From {min} to {max}.",
            Validate = v => v < min || v > max ? $"Enter a number from {min} to {max}." : null,
        };

        static void FindProjectDir(IWorkflowDesignApi api)
        {
            // PROTOTYPE: find where Studio says the project is, for the Subprocess check.
            foreach (var p in api.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = null;
                try { v = p.GetValue(api); } catch { }
                T($"api.{p.Name}: {p.PropertyType.Name} = {(v == null ? "null" : v.GetType().FullName)}");
                if (v == null) continue;
                foreach (var m in v.GetType().GetMethods().Where(m => m.GetParameters().Length == 0 && m.ReturnType == typeof(string) && m.Name.Contains("Dir", StringComparison.OrdinalIgnoreCase) || m.Name.Contains("Path", StringComparison.OrdinalIgnoreCase) && m.GetParameters().Length == 0 && m.ReturnType == typeof(string)))
                {
                    try { var r = (string)m.Invoke(v, null); T($"  {p.Name}.{m.Name}() = {r}"); if (r != null && Rules.ProjectDir == null && Directory.Exists(r)) Rules.ProjectDir = r; } catch (Exception e) { T($"  {p.Name}.{m.Name}() threw {e.GetType().Name}"); }
                }
            }
            T($"ProjectDir = {Rules.ProjectDir}");
        }
    }
}
