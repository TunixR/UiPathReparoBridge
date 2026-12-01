// PROTOTYPE for ReparoHome#82: throwaway, never merged.
// What reaches a Recovery wait when Orchestrator stops or kills the job?
//  - ReparoProcess82 is Reparo Process cut down to its fault path: a UI failure in Body is handled in the
//    FaultCallback, which schedules RecoveryWait82 (async, as in #48) where the real Bridge waits for `done`.
//  - Every Cancel and Abort override logs, so a run shows which of them Orchestrator's Stop and Kill reach.
//  - The wait polls IWorkflowRuntime.RobotSettings.ShouldStop, the flag UiPath's own Should Stop activity reads.
//  - proto48\mode82.txt switches behaviour per run without repacking: "stopEnds=1 wait=600".
using System;
using System.Activities;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using UiPath.Robot.Activities.Api;

namespace Reparo.UiPathBridge
{
    public static class Log
    {
        public const string Dir = @"C:\Users\reparo\UiPath\reparo\proto48";
        public static IExecutorRuntime Rt;
        /// seconds the wait's Cancel blocks, standing in for sending `abort` and `report_result`
        public static int CancelDelay;
        static int _exitHooked;

        public static void Write(string label, string s)
        {
            var line = $"{DateTime.Now:HH:mm:ss.fff} [{label}] {s}";
            try { File.AppendAllText(Path.Combine(Dir, "trace82.log"), line + Environment.NewLine); } catch { }
            try { Rt?.LogMessage(new LogMessage { EventType = System.Diagnostics.TraceEventType.Information, Message = "[probe82] " + line }); } catch { }
        }

        public static void HookExit()
        {
            if (Interlocked.Exchange(ref _exitHooked, 1) == 1) return;
            AppDomain.CurrentDomain.ProcessExit += (_, __) => Write("exit", "ProcessExit: the Executor is shutting down cleanly");
        }

        public static (bool stopEnds, int wait) Mode()
        {
            bool stopEnds = false; int wait = 600; CancelDelay = 0;
            try
            {
                foreach (var kv in File.ReadAllText(Path.Combine(Dir, "mode82.txt")).Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = kv.Split('=');
                    if (p[0] == "stopEnds") stopEnds = p[1] == "1";
                    if (p[0] == "wait") wait = int.Parse(p[1]);
                    if (p[0] == "cancelDelay") CancelDelay = int.Parse(p[1]);
                }
            }
            catch { }
            return (stopEnds, wait);
        }
    }

    /// Reads RobotSettings.ShouldStop the way UiPath.Core.Activities.ShouldStop does, without a compile-time
    /// reference to UiPath.Activities.Contracts (it ships with the Executor).
    public static class StopFlag
    {
        public static object RobotSettings(ActivityContext ctx)
        {
            var t = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch (ReflectionTypeLoadException e) { return e.Types.Where(x => x != null); } catch { return Array.Empty<Type>(); } })
                .FirstOrDefault(x => x.IsInterface && x.Name == "IWorkflowRuntime" && x.GetProperty("RobotSettings") != null);
            if (t == null) { Log.Write("stop", "IWorkflowRuntime not found"); return null; }
            var rt = typeof(ActivityContext).GetMethod("GetExtension").MakeGenericMethod(t).Invoke(ctx, null);
            Log.Write("stop", $"IWorkflowRuntime = {t.AssemblyQualifiedName}; extension {(rt == null ? "null" : rt.GetType().FullName)}");
            return rt == null ? null : t.GetProperty("RobotSettings").GetValue(rt);
        }

        public static bool Read(object settings)
        {
            if (settings == null) return false;
            var p = settings.GetType().GetInterfaces().Select(i => i.GetProperty("ShouldStop")).FirstOrDefault(x => x != null)
                    ?? settings.GetType().GetProperty("ShouldStop");
            return p != null && (bool)p.GetValue(settings);
        }

        public static string Dump(object settings)
        {
            if (settings == null) return "null";
            var props = settings.GetType().GetInterfaces().SelectMany(i => i.GetProperties()).Concat(settings.GetType().GetProperties())
                .GroupBy(p => p.Name).Select(g => g.First());
            return settings.GetType().FullName + " { " + string.Join(", ", props.Select(p => { try { return p.Name + "=" + p.GetValue(settings); } catch { return p.Name + "=?"; } })) + " }";
        }
    }

    public sealed class ReparoProcess82 : NativeActivity
    {
        public Activity Body { get; set; }
        readonly RecoveryWait82 _wait = new RecoveryWait82 { DisplayName = "Reparo: Recovery wait" };
        readonly Variable<Exception> _fault = new Variable<Exception>("reparoFault");

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            if (Body != null) metadata.AddChild(Body);
            metadata.AddImplementationChild(_wait);
            metadata.AddImplementationVariable(_fault);
        }

        protected override void Execute(NativeActivityContext context)
        {
            Log.Rt = context.GetExtension<IExecutorRuntime>();
            Log.HookExit();
            try
            {
                var j = Log.Rt?.RunningJobInformation;
                Log.Write("process", $"start; pid {Environment.ProcessId}; job {j?.JobId} folder '{j?.FolderName}' process '{j?.ProcessName}' initiatedBy {j?.InitiatedBy}");
            }
            catch (Exception e) { Log.Write("process", "RunningJobInformation: " + e.GetType().Name + ": " + e.Message); }
            Log.Write("process", "RobotSettings at start: " + StopFlag.Dump(StopFlag.RobotSettings(context)));
            if (Body != null) context.ScheduleActivity(Body, BodyDone, OnFault);
        }

        void BodyDone(NativeActivityContext c, ActivityInstance i) => Log.Write("process", $"body ended {i.State}");

        void OnFault(NativeActivityFaultContext c, Exception e, ActivityInstance src)
        {
            Log.Write("process", $"FaultCallback: {e.GetType().Name}: {e.Message}; starting the Recovery wait");
            c.HandleFault();
            _fault.Set(c, e);
            c.ScheduleActivity(_wait, WaitDone);
        }

        void WaitDone(NativeActivityContext c, ActivityInstance i, string result)
        {
            Log.Write("process", $"Recovery wait ended {i.State}, result '{result}'; IsCancellationRequested={c.IsCancellationRequested}");
            if (c.IsCancellationRequested)
            {
                // Kill: the real Bridge has sent `abort` from the wait's Cancel; never rethrow while being canceled
                Log.Write("process", "cancellation requested: marking Reparo Process canceled");
                c.MarkCanceled();
                return;
            }
            if (result == "done") { Log.Write("process", "Recovery succeeded (simulated): completing"); return; }
            Log.Write("process", $"Recovery ended '{result}': rethrowing the original exception");
            ExceptionDispatchInfo.Capture(_fault.Get(c)).Throw();
        }

        protected override void Cancel(NativeActivityContext context)
        {
            Log.Write("process", "CANCEL called on Reparo Process");
            context.CancelChildren();
        }

        protected override void Abort(NativeActivityAbortContext context)
        {
            Log.Write("process", $"ABORT called on Reparo Process: {context.Reason?.GetType().Name}: {context.Reason?.Message}");
            base.Abort(context);
        }
    }

    /// The Recovery's wait for Reparo. The real Bridge sends `abort` where this logs CANCEL.
    public sealed class RecoveryWait82 : AsyncCodeActivity<string>
    {
        protected override IAsyncResult BeginExecute(AsyncCodeActivityContext context, AsyncCallback callback, object state)
        {
            var (stopEnds, wait) = Log.Mode();
            var settings = StopFlag.RobotSettings(context);
            var cts = new CancellationTokenSource();
            context.UserState = cts;
            var done = Path.Combine(Log.Dir, "done82.txt");
            try { File.Delete(done); } catch { }
            Log.Write("wait", $"waiting up to {wait} s for {done}; stopEnds={stopEnds}; ShouldStop now {StopFlag.Read(settings)}");
            var task = Task.Run(() =>
            {
                var sw = System.Diagnostics.Stopwatch.StartNew(); bool seen = false; long beat = 0;
                while (sw.Elapsed.TotalSeconds < wait)
                {
                    cts.Token.ThrowIfCancellationRequested();
                    if (File.Exists(done)) return "done";
                    bool s = StopFlag.Read(settings);
                    if (s && !seen) { seen = true; Log.Write("wait", $"ShouldStop became true after {sw.Elapsed.TotalSeconds:F1} s"); if (stopEnds) return "stop"; }
                    if (sw.ElapsedMilliseconds / 30000 > beat) { beat = sw.ElapsedMilliseconds / 30000; Log.Write("wait", $"still waiting, {beat * 30} s; ShouldStop {s}"); }
                    Thread.Sleep(250);
                }
                return "timeout";
            }, cts.Token);
            var tcs = new TaskCompletionSource<string>(state);
            task.ContinueWith(t =>
            {
                if (t.IsFaulted) tcs.TrySetException(t.Exception.InnerExceptions);
                else if (t.IsCanceled) tcs.TrySetCanceled();
                else tcs.TrySetResult(t.Result);
                callback?.Invoke(tcs.Task);
            });
            return tcs.Task;
        }

        protected override string EndExecute(AsyncCodeActivityContext context, IAsyncResult result)
        {
            var t = (Task<string>)result;
            Log.Write("wait", $"EndExecute: task {t.Status}");
            return t.Status == TaskStatus.RanToCompletion ? t.Result : "canceled";
        }

        protected override void Cancel(AsyncCodeActivityContext context)
        {
            Log.Write("wait", "CANCEL called on the Recovery wait (the real Bridge sends `abort` here)");
            for (int k = 0; k < Log.CancelDelay; k++) { Thread.Sleep(1000); Log.Write("wait", $"  still in Cancel, {k + 1} s"); }
            (context.UserState as CancellationTokenSource)?.Cancel();
            base.Cancel(context);
        }
    }
}
