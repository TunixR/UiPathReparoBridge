using System.Globalization;
using Reparo.UiPathBridge.Core;

const string Failed = "Main-ReparoEvent_1";
var approve = new BlockDefinition(Failed, "Confirm the approval", Shape.Event, []);
var activity = new BlockDefinition("Main-ReparoActivity_1", "Approve the request", Shape.Sequence, [[approve]]);
var process = new BlockDefinition("Main-ReparoProcess_1", "Approve a spending request", Shape.Sequence, [[activity]]);
var limits = new RecoveryLimits(int.Parse(args[0], CultureInfo.InvariantCulture), Seconds(args[1]), args.Length > 2 ? Seconds(args[2]) : RecoveryLimits.Default.Deadline);
var reparo = new RecoveryClient(new(Environment.GetEnvironmentVariable("REPARO_BASE_URL")!), Environment.GetEnvironmentVariable("REPARO_ROBOT_KEY")!, limits);
var run = new Run(process, reparo, _ => new Modalities(new ProbeModality()), Log);

await run.RecoveryOf(Failed, new(FailureKind.UiFailure, new(ErrorCode.UiActionFailed, "A UI action in this Event failed (UiAutomationException).")))!(default);
var recovered = run.StepFor(Failed) == NextStep.RunFromStart;
await run.EndAsync(recovered ? RunEnd.ReachedEnd : RunEnd.Failure);
return recovered ? 0 : 1;

static TimeSpan Seconds(string text) => TimeSpan.FromSeconds(double.Parse(text, CultureInfo.InvariantCulture));

static void Log(System.Diagnostics.TraceEventType level, string message) => Console.WriteLine($"{level} {message}");
