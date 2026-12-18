using System.Globalization;
using System.Net;
using System.Security;
using Reparo.UiPathBridge.Core;

const string Opened = "Main-ReparoEvent_1";
const string Failed = "Main-ReparoEvent_2";
var open = new BlockDefinition(Opened, "Open the request", Shape.Event, []);
var approve = new BlockDefinition(Failed, "Confirm the approval", Shape.Event, []);
var activity = new BlockDefinition("Main-ReparoActivity_1", "Approve the request", Shape.Sequence, [new Arm([open, approve])]);
var process = new BlockDefinition("Main-ReparoProcess_1", "Approve a spending request", Shape.Sequence, [new Arm([activity])]);
var limits = new RecoveryLimits(int.Parse(args[0], CultureInfo.InvariantCulture), Seconds(args[1]), args.Length > 2 ? Seconds(args[2]) : null);
var reparo = new RecoveryClient(new(Environment.GetEnvironmentVariable("REPARO_BASE_URL")!), new NetworkCredential(string.Empty, Environment.GetEnvironmentVariable("REPARO_ROBOT_KEY")).SecurePassword, limits, Environment.GetEnvironmentVariable("REPARO_EVAL_AGENT_ID") is { } agent ? new Guid(agent) : null);
var run = new Run(process, "1", new(ModelFormat.Bpmn, new(AppContext.BaseDirectory, "Main.xaml")), reparo, _ => new Modalities(new ProbeModality()), Log);

run.EnterEvent(Opened).ActionSucceeded("1.4", new ProbeClick(), stateBefore: "Pending", stateAfter: null, "Spending requests", DateTimeOffset.UtcNow);
run.CloseEvent(Opened, DateTimeOffset.UtcNow);
run.EnterEvent(Failed, new("budget", typeof(int), 400), new("rate", typeof(decimal), 1.2345678901234567890123m), new("password", typeof(SecureString), new SecureString())).Started(new ProbeClick());
await run.RecoveryOf(Failed, new(FailureKind.UiFailure, new(ErrorCode.UiActionFailed, "A UI action in this Event failed (UiAutomationException).")), "Spending requests")!(default);
var recovered = run.StepFor(Failed) == NextStep.RunFromStart;
foreach (var (name, value) in run.ResumeVariables)
{
    Console.WriteLine(FormattableString.Invariant($"Resumed {name} {value}"));
}

await run.EndAsync(recovered ? RunEnd.ReachedEnd : RunEnd.Failure);
return recovered ? 0 : 1;

static TimeSpan Seconds(string text) => TimeSpan.FromSeconds(double.Parse(text, CultureInfo.InvariantCulture));

static void Log(System.Diagnostics.TraceEventType level, string message) => Console.WriteLine($"{level} {message}");
