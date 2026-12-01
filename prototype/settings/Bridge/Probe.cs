// PROTOTYPE for ReparoHome#77: throwaway, never merged.
// Registers a "Reparo" Project Settings tab, then probes every place a setting could come from at run time.
using System;
using System.Activities;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UiPath.Robot.Activities.Api;
using UiPath.Studio.Activities.Api;
using UiPath.Studio.Activities.Api.Settings;

namespace Reparo.UiPathBridge
{
    public class SettingsRegistration : IRegisterWorkflowDesignApi
    {
        public void Initialize(IWorkflowDesignApi api)
        {
            Log.Write("design", $"Initialize; HasFeature(Settings)={api.HasFeature(DesignFeatureKeys.Settings)}");
            if (!api.HasFeature(DesignFeatureKeys.Settings)) return;
            var cat = new SettingsCategory { Key = "Reparo", Header = "Reparo", Description = "PROTOTYPE #77: where the UiPath Bridge reads its settings" };
            api.Settings.AddCategory(cat);
            var sec = new SettingsSection { Key = "Reparo.Connection", Title = "Connection", IsExpanded = true };
            api.Settings.AddSection(cat, sec);
            api.Settings.AddSetting(sec, new SingleValueEditorDescription<string> { Key = "Reparo.Connection.BaseUrl", Label = "Base URL", DefaultValue = "http://default.invalid" });
            api.Settings.AddSetting(sec, new SingleValueSelectorDescription { Key = "Reparo.Connection.ModelFormat", Label = "Model format", Values = new[] { "xaml", "bpmn", "compact" }, DefaultValue = "xaml" });
            api.Settings.AddSetting(sec, new SingleValueEditorDescription<int> { Key = "Reparo.Connection.SilenceTimeoutSeconds", Label = "Silence timeout (s)", DefaultValue = 120 });
            api.Settings.AddSetting(sec, new SingleValueEditorDescription<string> { Key = "Reparo.Connection.RobotKey", Label = "Robot key (PROBE: where would a secret land?)", DefaultValue = "" });
            var set = Environment.GetEnvironmentVariable("REPARO_PROBE_SET");
            if (!string.IsNullOrEmpty(set))
                foreach (var kv in set.Split(';').Select(p => p.Split('=', 2)).Where(p => p.Length == 2))
                    Log.Write("design", $"TrySetValue({kv[0]}, {kv[1]}) = {api.Settings.TrySetValue(kv[0], kv[1])}");
        }
    }

    static class Log
    {
        public static readonly string Path = @"C:\Users\reparo\UiPath\reparo\proto48\trace77.log";
        public static void Write(string who, string line)
        {
            try { File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss.fff} [pid {Environment.ProcessId}] {who}: {line}{Environment.NewLine}"); } catch { }
        }
    }

    public class SettingsProbe : CodeActivity
    {
        public string Label { get; set; } = "probe";

        static readonly string[] Keys = { "Reparo.Connection.BaseUrl", "Reparo.Connection.ModelFormat", "Reparo.Connection.SilenceTimeoutSeconds", "Reparo.Connection.RobotKey", "BaseUrl", "Connection.BaseUrl", "Reparo.BaseUrl" };

        protected override void Execute(CodeActivityContext context)
        {
            void W(string s) => Log.Write(Label, s);
            var rt = context.GetExtension<IExecutorRuntime>();
            if (rt == null) { W("no IExecutorRuntime"); return; }
            W($"HasFeature Settings={rt.HasFeature(ExecutorFeatureKeys.Settings)} RJI9={rt.HasFeature(ExecutorFeatureKeys.RunningJobInformationV9)} Config={rt.HasFeature(ExecutorFeatureKeys.Configuration)} AP3={rt.HasFeature(ExecutorFeatureKeys.AccessProviderV3)}");
            try
            {
                var j = rt.RunningJobInformation;
                W($"job: InitiatedBy={j.InitiatedBy} IsChildExecutor={j.IsChildExecutor} JobId={j.JobId} ProcessName={j.ProcessName} ProcessVersion={j.ProcessVersion} ProjectDirectory={j.ProjectDirectory} WorkflowFilePath={j.WorkflowFilePath}");
                if (j.InternalArgumentsDictionary != null) W("InternalArgumentsDictionary keys: " + string.Join(",", j.InternalArgumentsDictionary.Keys));
                var sd = System.IO.Path.Combine(j.ProjectDirectory ?? ".", ".settings");
                if (Directory.Exists(sd))
                    foreach (var f in Directory.GetFiles(sd, "*", SearchOption.AllDirectories))
                        W($".settings file {f.Substring(sd.Length)} ({new FileInfo(f).Length} B): {File.ReadAllText(f).Replace("\r", "").Replace("\n", " ")}");
                else W($"no {sd}");
            }
            catch (Exception e) { W("job info: " + e.GetType().Name + " " + e.Message); }
            try
            {
                var s = rt.Settings;
                W($"Settings reader: {(s == null ? "null" : s.GetType().FullName)}");
                if (s != null)
                    foreach (var k in Keys)
                    {
                        var okS = s.TryGetValue<string>(k, out var vs);
                        var okI = s.TryGetValue<int>(k, out var vi);
                        W($"  TryGetValue({k}): string {okS} '{vs}', int {okI} {vi}");
                    }
            }
            catch (Exception e) { W("Settings: " + e.GetType().Name + " " + e.Message); }
            try
            {
                if (rt.HasFeature(ExecutorFeatureKeys.Configuration) && rt.Configuration?.ExtendedSettings != null)
                    W("Configuration.ExtendedSettings keys: " + string.Join(",", rt.Configuration.ExtendedSettings.Keys));
            }
            catch (Exception e) { W("Configuration: " + e.GetType().Name + " " + e.Message); }
            foreach (EnvironmentVariableTarget t in new[] { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine })
            {
                var v = Environment.GetEnvironmentVariable("REPARO_ROBOT_KEY", t);
                W($"env REPARO_ROBOT_KEY [{t}]: {(v == null ? "unset" : "set, length " + v.Length)}");
            }
            try
            {
                if (rt.HasFeature(ExecutorFeatureKeys.AccessProviderV3))
                {
                    var ap = rt.AccessProvider;
                    foreach (var scope in new[] { "OR.Assets", "OR.Execution" })
                    {
                        try
                        {
                            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                            var tu = System.Threading.Tasks.Task.Run(() => ap.GetResourceUrl(scope, cts.Token));
                            var url = tu.Wait(TimeSpan.FromSeconds(15)) ? tu.Result : "(timeout 15 s)";
                            var tt = System.Threading.Tasks.Task.Run(() => ap.GetAccessToken(scope, false, cts.Token));
                            var tok = tt.Wait(TimeSpan.FromSeconds(15)) ? tt.Result : "";
                            if (!tt.IsCompleted) url += " token timeout 15 s";
                            W($"AccessProvider {scope}: url={url} token={(string.IsNullOrEmpty(tok) ? "none" : "length " + tok.Length)}");
                        }
                        catch (Exception e) { W($"AccessProvider {scope}: {e.GetType().Name} {e.Message}"); }
                    }
                }
            }
            catch (Exception e) { W("AccessProvider: " + e.GetType().Name + " " + e.Message); }
            W("done");
        }
    }
}
