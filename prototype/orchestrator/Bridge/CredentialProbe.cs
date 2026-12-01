// PROTOTYPE for ReparoHome#82 (copied from #77): throwaway, never merged.
// Reads an Orchestrator Credential asset the way Reparo Process would: UiPath's own Get Credential as a hidden
// (implementation) child, its outputs bound to implementation variables, so no author-visible UiPath variable,
// argument or property ever holds the key. Logs only lengths, never the value.
using System;
using System.Activities;
using System.Linq;
using System.Net;
using System.Security;

namespace Reparo.UiPathBridge
{
    public class CredentialProbe : NativeActivity
    {
        public string AssetName { get; set; } = "ReparoProbeKey";
        public string Label { get; set; } = "cred";
        public string FolderPath { get; set; }

        readonly Variable<string> _user = new Variable<string>("reparoHiddenUser");
        readonly Variable<SecureString> _pass = new Variable<SecureString>("reparoHiddenPass");
        Activity _get;

        static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name, false)).FirstOrDefault(t => t != null);

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            if (_get == null)
            {
                var t = Find("UiPath.Core.Activities.GetRobotCredential");
                if (t == null) { Log.Write(Label, "GetRobotCredential type not found"); }
                else
                {
                    _get = (Activity)Activator.CreateInstance(t);
                    _get.DisplayName = "Reparo: read the Robot key";
                    t.GetProperty("AssetName").SetValue(_get, new InArgument<string>(AssetName));
                    t.GetProperty("Username").SetValue(_get, new OutArgument<string>(_user));
                    t.GetProperty("Password").SetValue(_get, new OutArgument<SecureString>(_pass));
                    if (!string.IsNullOrEmpty(FolderPath)) t.GetProperty("FolderPath").SetValue(_get, new InArgument<string>(FolderPath));
                    
                }
            }
            metadata.AddImplementationVariable(_user);
            metadata.AddImplementationVariable(_pass);
            if (_get != null) metadata.AddImplementationChild(_get);
        }

        protected override void Execute(NativeActivityContext context)
        {
            if (_get == null) { Log.Write(Label, "nothing to schedule"); return; }
            Log.Write(Label, $"scheduling Get Credential for '{AssetName}' in folder '{FolderPath}'");
            context.ScheduleActivity(_get, Done, Faulted);
        }

        void Done(NativeActivityContext context, ActivityInstance _)
        {
            var u = _user.Get(context); var p = _pass.Get(context);
            var plain = p == null ? null : new NetworkCredential("", p).Password;
            Log.Write(Label, $"Get Credential done: username length {u?.Length ?? -1}, password length {plain?.Length ?? -1}, starts 'probe-asset' {plain?.StartsWith("probe-asset") ?? false}");
        }

        void Faulted(NativeActivityFaultContext context, Exception e, ActivityInstance _)
        {
            Log.Write(Label, $"Get Credential faulted: {e.GetType().FullName}: {e.Message}");
            context.HandleFault();
        }
    }
}
