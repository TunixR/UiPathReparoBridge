using Reparo.UiPathBridge.Core;

const string Failed = "Main-ReparoEvent_1";
var approve = new BlockDefinition(Failed, "Confirm the approval", Shape.Event, []);
var activity = new BlockDefinition("Main-ReparoActivity_1", "Approve the request", Shape.Sequence, [[approve]]);
var process = new BlockDefinition("Main-ReparoProcess_1", "Approve a spending request", Shape.Sequence, [[activity]]);
var reparo = Settings.ClientFrom(Environment.GetEnvironmentVariable, Log);
var run = new Run(process, reparo, Log);

await run.RecoveryOf(Failed)!(default);
var recovered = run.StepFor(Failed) == NextStep.RunFromStart;
await run.EndAsync(recovered);
return recovered ? 0 : 1;

static void Log(System.Diagnostics.TraceEventType level, string message) => Console.WriteLine($"{level} {message}");
