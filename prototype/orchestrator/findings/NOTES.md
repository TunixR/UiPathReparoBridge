# PROTOTYPE notes: Orchestrator and the UiPath Bridge: Assets and a Stop during a Recovery (ReparoHome#82)

Throwaway branch `prototype/orchestrator`, never merged. Package `Reparo.UiPathBridge.Activities` 0.0.1-proto.82.2,
process `Proto82Orchestrator` (1.0.1) in the tenant's `Shared` folder, run on reparo-win (Studio/Robot 25.10.19, attended
StudioPro robot through the Personal Workspace machine). Driven from the host through an External Application
(client credentials, Orchestrator REST) and the guest agent.

The probe: `ReparoProcess82` is Reparo Process cut down to its fault path. A simulated UI failure in its Body reaches
its FaultCallback, which schedules `RecoveryWait82` (async, as in ReparoHome#48), where the real Bridge waits for `done`.
Every Cancel and Abort override logs; the wait polls `IWorkflowRuntime.RobotSettings.ShouldStop`. `mode82.txt` switches
behaviour per run. Records go to `proto48\trace82.log` and, through `IExecutorRuntime.LogMessage`, to the job's logs.

## Decided with the owner (2026-12-01)
- **A soft Stop during a Recovery ends it.** The wait watches `ShouldStop`, sends `abort` (`JobStopped`), and Reparo
  Process rethrows the original UI exception, as a failed Recovery does. A UI failure that comes while `ShouldStop` is
  already true gets no Recovery.
- **A Kill during a Recovery:** in the wait's Cancel, send `abort` (`JobKilled`) at once, then `report_result` with
  `success: false`, best effort within about 2 s, then mark Reparo Process canceled. Never rethrow while being canceled.
- **Codes:** `JobStopped` and `JobKilled`, the Bridge's own, like the Playwright Bridge's `RecoverySilenceTimeout`.

## Verified
| Probe | Result |
| --- | --- |
| Starting a job | `StartJobs` from the API fails: `Shared` has no Unattended or Development runtimes on its machine templates (2818). `UiRobot execute --process-name Proto82Orchestrator --folder Shared` starts a real Orchestrator job: Type Attended, RuntimeType StudioPro, SourceType CommandLine, `RunningJobInformation` gives the job key and folder `Shared` |
| Credential asset | `GetRobotCredential` as a hidden child read `ReparoProbeKey` from the job's folder with **no folder setting**, in every job |
| Soft Stop (`StopJobs` SoftStop) | `RobotSettings.ShouldStop` turns true within 250 ms. No Cancel, no Abort. The job shows `Stopping` and stays there (watched 4 min) until the workflow ends: the Robot never escalates by itself |
| Soft Stop, Bridge ends the Recovery and rethrows | Job `Faulted`, Info the original exception (`probe82: simulated UI failure`, its stack, "at ReparoProcess82 'Reparo Process'"), as without Reparo |
| Kill (`StopJobs` Kill) | Reparo Process's Cancel, then the wait's Cancel, within about 1 s; `ShouldStop` turns true as well. Canceled cleanly (`MarkCanceled`): job `Stopped`, Info `Job canceled`, Executor `ProcessExit` 0.3 s later |
| Kill, Cancel blocking | The Executor exited 6.3 s after Cancel began, Cancel still blocked; Orchestrator showed `Stopped`, Info `Job was stopped (forced)!` at 4 s. That bounds the Bridge's time to send `abort` and `report_result` |
| Kill, rethrow during cancel | Rethrowing the original exception from the wait's completion while canceled: Reparo Process's Abort runs, the job ends `Stopped` with Info "The activity 'Reparo Process' threw or propagated an exception while being canceled" |
| Job logs | Every Bridge record through `IExecutorRuntime.LogMessage` was in Orchestrator's job logs (`RobotLogs` by job key) while the Recovery still waited, 30 s heartbeats included |
| Queues | The External Application created `Proto82AcceptanceQueue` in `Shared` (auto retry, 1 retry) |
| A 10 min Recovery | The job stayed `Running` ("Job started processing") for the whole 600 s wait, with no Orchestrator time limit stepping in; at the deadline the Bridge rethrew and the job ended `Faulted` with the original exception (`deadline.log`, `deadline-trace.log`). An exception escaping the root also runs Reparo Process's Abort: WF aborts the instance |

## Not verified
- An Unattended job: the tenant's `Shared` folder has no Unattended runtimes. Stop and Kill reach the Executor through
  the same Robot channel, so the behaviour should match, but it wasn't seen.
- `report_result` actually sent from Cancel within the window: the probe only blocked Cancel for 30 s and saw the
  Executor exit after about 6 s.

## Gotchas
- `IWorkflowRuntime` is `UiPath.Activities.Contracts.IWorkflowRuntime`, shipped with the Executor (implementation
  `UiPath.Executor.WorkflowRuntime`), not in `UiPath.Activities.Api`: the probe finds it by name through reflection.
  `RobotSettings` is the same object, with `ShouldStop`.
- UiPath's Should Stop activity is `return context.GetExtension<IWorkflowRuntime>().RobotSettings.ShouldStop;`
  (UiPath.System.Activities 26.10.1, decompiled with ilspycmd).
- `AsyncCodeActivity` has no Abort override in UiPath.Workflow 6.
- Orchestrator's `RobotLogs.TimeStamp` carries a `Z` but holds the machine's local time.
