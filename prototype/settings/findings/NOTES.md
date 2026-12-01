# PROTOTYPE notes: Settings in a UiPath run: where the UiPath Bridge reads them (ReparoHome#77)

Throwaway branch `prototype/settings`, never merged. Package `Reparo.UiPathBridge.Activities` 0.0.1-proto.77.4, project
`Proto77Settings`, on reparo-win (Studio/Robot 25.10.19, `UiPath.Activities.Api` 24.10.1 as a private dependency).

The question: where does the UiPath Bridge get its settings, and can it read its own Project Settings at run time,
in-run and in an Isolated invoke? And where can the Robot key come from, given that it must never be in the XAML,
`project.json`, a log, or any property, argument or UiPath variable that tracing logs (ReparoHome#76)?

## Decided with the owner (2026-12-01)
- **A "Reparo" Project Settings tab, per project,** holds every setting except the Robot key. Studio keeps Debug and
  Run values.
- **`REPARO_*` environment variables override it per machine,** so one package can point at staging or production.
- **The Robot key comes from a Credential asset when one is named, otherwise from `REPARO_ROBOT_KEY`.**
- **A missing or malformed setting runs the Process without Reparo,** with one Error log record.

## Verified
| Probe | Result |
| --- | --- |
| Runtime read | `context.GetExtension<IExecutorRuntime>().Settings.TryGetValue<T>(key, out v)` (`ExecutorFeatureKeys.Settings`, Executor 19.8+). Full keys only (`Reparo.Connection.BaseUrl`); `T` is string, bool, int, double or an array of those, and an int setting reads as int or string |
| In-run, in-process invoke, Isolated invoke | All three read the same values. The Isolated child is its own process (`IsChildExecutor=True`) |
| Profile | A run from the project (`uip rpa run`, InitiatedBy Studio) reads `.settings\Debug`. A published package (`UiRobot.exe execute`, InitiatedBy CommandLine) reads `.settings\Release` (Studio's Run values) |
| Storage | `.settings\{Debug,Release,Design}\settings-<hash>.json`, flat `{"key":"string"}`. Our package's hash is `4da0d141`. `uip rpa run` validation runs the design-time `IRegisterWorkflowDesignApi` and writes the defaults itself |
| Shipping | `uip rpa pack` puts the whole `.settings` folder in `content/.settings`, both profiles, in plain text (a fake key typed there was in the .nupkg) |
| `REPARO_ROBOT_KEY` | Set for the Robot's user while the Robot runs, it is **not** in the Executor's process environment (the Robot started before it), but `Environment.GetEnvironmentVariable(name, User)` reads it from the registry at once |
| Orchestrator token | `IExecutorRuntime.AccessProvider.GetAccessToken("OR.Assets")` returns a token in Studio and CommandLine runs. `GetResourceUrl` returned empty. The first call in a fresh Studio session blocked the run (killed after 180 s), later calls took about 3 ms. Not used |
| Credential asset | UiPath's `GetRobotCredential` run as an implementation child of a Bridge activity, its outputs bound to implementation variables (`string`, `SecureString`): the key arrives (length and prefix checked). With the job's folder (`UiRobot execute --folder Shared`) it needs no `FolderPath`. A run from Studio has no folder (`A folder is required for this action`, 1101) unless `FolderPath` is set. A missing asset: `OrchestratorHttpException` 404 (1002). A wrong folder: 400 (1100). About 100 to 470 ms per read |
| Logs | The plain key is in no line of the Execution log, at the Robot's default Information level. Verbose wasn't reached: `uip rpa run --log-level` sets the CLI's own level, and the Robot's level is set in the Assistant |

## Not verified
- The hidden Get Credential's variables at Verbose tracing. WF tracking reads only public variables, so they should
  stay out, but this goes with the Verbose checks ReparoHome#76 already left open.
- A real Orchestrator job (the VM runs through Studio and `UiRobot execute`). `--folder` stands in for the job's folder.
- The `My Workspace` folder path: the probe's name for it was wrong (1100). It doesn't matter for the decision.

## Gotchas
- The XAML name of Invoke Workflow File's Isolated checkbox is `UnSafe`.
- `UiPath.Activities.Api` isn't in the VM's offline NuGet cache: build with the online feeds.
- `UiRobot execute --file` runs a cached copy of `<id>\<version>` from `C:\Users\reparo\.nuget\packages`: delete it after repacking the same version.
- A package only carries a workflow that is an entry point, or that one invokes.
