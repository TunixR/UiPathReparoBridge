# Technical debt

Shortcuts and deferred fixes in our own code, tests and docs that we know about and left for now.

A gap isn't debt. A limit that UiPath, the robot contract or the spec sets goes in the guide, and work nobody has done
yet gets a ticket. What only the Playwright Bridge has is in [`.github/release-notes.md`](.github/release-notes.md).

## Secrets

### A field that shows `***` counts as a password field

- **What:** `***` is both the mask and the sign that a field holds a password. A Task that types into an ordinary field
  showing exactly `***` becomes Secret, and Reparo has less to repair it with.
- **Where:** `ElementState.Read`, `TaskEvent.NoticePasswordField`
- **Why it was left:** It is rare, and it hides too much rather than too little.
- **Paying it off:** Have `ReadElementState` return a type that says "password field" apart from the text.
- **Source:** [#75](https://github.com/TunixR/UiPathReparoBridge/pull/75)

### Studio misses secure text typed inside a library's UiPath activity

- **What:** In the run, a Task is Secret when any UiPath activity under it types secure text. Studio looks only at the
  UiPath activities the author placed. For one that a library's UiPath activity runs inside itself, the designer doesn't
  show the Task as Secret and RP-VAL-022 doesn't warn.
- **Where:** `ReparoTask.ItselfTypesSecureText`, used by `ValidationRules.SentVariablesInASecretTask` and
  `ReparoTaskDesigner`, against `ReparoTask.HoldsSecret`
- **Why it was left:** `HoldsSecret` calls `WorkflowInspectionServices.GetActivities`, which throws inside a validation
  constraint and writes into UiPath activities that Studio is validating.
- **Paying it off:** A way to list what a library's UiPath activity runs without that call, for example on a copy
  of it.
- **Source:** [#60](https://github.com/TunixR/UiPathReparoBridge/pull/60)

## UI log and payload

### A state read that times out keeps running

- **What:** After 500 ms the run goes on without the state, but the read isn't stopped. One that never answers keeps its
  thread until the Windows process ends.
- **Where:** `UiTracker.StateOf`
- **Why it was left:** UiPath's `UiElement` can't be cancelled. Each read has a thread of its own, so a stuck one
  doesn't take a thread the run needs.
- **Paying it off:** Read in a Windows process that can be ended, or stop reading states in a run after one gets stuck.
- **Source:** [#51](https://github.com/TunixR/UiPathReparoBridge/issues/51),
  [#68](https://github.com/TunixR/UiPathReparoBridge/pull/68)

### The `xaml` model may hold data only the designer uses

- **What:** `IconBase64`, `InformativeScreenshot` and `DesignTimeRectangle` stay in the Process model, and make it
  larger.
- **Where:** `XamlModel.DesignerOnly`
- **Why it was left:** They look designer-only, but they aren't on the list agreed in
  [ReparoHome#64](https://github.com/TunixR/ReparoHome/issues/64), and no UiPath documentation was found that says so.
- **Paying it off:** Decide whether they tell Reparo anything. If not, add them to `DesignerOnly`, with a test.
- **Source:** [#53](https://github.com/TunixR/UiPathReparoBridge/pull/53)

## The run

### Every Event writes and reads back every Variable as it starts

- **What:** Until a failure goes to Reparo, each Event starts by turning all the Variables into JSON and back, so a
  large DataTable makes each one slower to start.
- **Where:** `Run.EnterTask`, `VariablesSnapshot`
- **Why it was left:** Nobody has measured it.
- **Paying it off:** Measure it with a large DataTable. If it is slow, keep the copy of a Variable that hasn't changed.
- **Source:** [#52](https://github.com/TunixR/UiPathReparoBridge/pull/52)

### A Variable that can't leave the run later on gives no Warning

- **What:** The Warning that names the Variables Reparo can't see or change checks their values once, as the run starts.
  One that gets such a value later isn't named.
- **Where:** `Run.Start`
- **Why it was left:** The ticket asked for a check at the start.
- **Paying it off:** Check again as each Event starts, and name each Variable once.
- **Source:** [#52](https://github.com/TunixR/UiPathReparoBridge/pull/52)

### A renamed Executor member fails without a log line

- **What:** The Bridge finds the Executor's `IWorkflowRuntime` by name, and in it the Stop flag and the case id's
  carrier. Without the flag, an Orchestrator Stop no longer ends a Recovery. Without the carrier, an invoked file's run
  takes the job's Key as its case id. If UiPath renames `IWorkflowRuntime`, both happen. Nothing in the log says so.
- **Where:** `ShouldStop`, `OuterCaseId`, `WorkflowRuntimeByName`
- **Why it was left:** `IWorkflowRuntime` ships with the Executor and not in `UiPath.Activities.Api`. A run without one,
  as in the unit tests, is normal and needs no Warning.
- **Paying it off:** In a run by the UiPath Robot, log one Warning when any of the three isn't found.
- **Source:** [#65](https://github.com/TunixR/UiPathReparoBridge/pull/65),
  [#67](https://github.com/TunixR/UiPathReparoBridge/pull/67)

## Block code

None of these changes what a run does.

### The design patterns page is behind the code

- **What:** `docs/design-patterns.md` lists the shapes as Sequence, Choice, Loop, Task and Jump, while the code also has
  separate ones for a Switch, for each kind of loop, and for Break and Continue. It says that the `xaml` model masks the
  catalogue's input properties, while the code masks every value outside a short list.
- **Where:** "Blocks: Composite" and "Text that may hold a secret: Value Object" in the page; `Shape`, `XamlMask`
- **Why it was left:** The masking sentence stayed by decision. Whether to fold the shapes was left to the owner.
- **Paying it off:** Decide whether to fold the shapes, then correct both sentences.
- **Source:** [#58](https://github.com/TunixR/UiPathReparoBridge/pull/58),
  [#60](https://github.com/TunixR/UiPathReparoBridge/pull/60)

### Reparo While enters a pass twice

- **What:** To continue at a pass, `Enter` first runs the condition, and is then called again for the same step. A flag
  tells the two calls apart.
- **Where:** `ReparoWhile.Enter`, `checkingEntry`
- **Why it was left:** Only Reparo While needs a check before it enters.
- **Paying it off:** Give `ReparoBlock` a step of its own for a check before entering.
- **Source:** [#58](https://github.com/TunixR/UiPathReparoBridge/pull/58)

### `ResumePoint` has fields that only one kind uses

- **What:** `Passes` and `Path` mean something only for `AtTask`. The other three kinds get empty arrays.
- **Where:** `Run.ResumePoint`
- **Why it was left:** It is private to `Run`.
- **Paying it off:** One record per kind, each with only its own fields.
- **Source:** [#58](https://github.com/TunixR/UiPathReparoBridge/pull/58)

### Both loops repeat how they leave

- **What:** Reparo While and Reparo For Each have the same `Completing`, which calls `Run.LeaveLoop`.
- **Where:** `ReparoWhile.Completing`, `ReparoForEach.Completing`
- **Why it was left:** It is one line in each.
- **Paying it off:** Do it in `ReparoBlock` for every block whose `Shape` is a loop.
- **Source:** [#58](https://github.com/TunixR/UiPathReparoBridge/pull/58)

## Studio and the retrofit

### A workflow file and a run may disagree on what is a read

- **What:** In a run, a UiPath UI activity with any Out argument is a read. In a workflow file, only one in the
  catalogue's table of outputs is. Some that can also act, such as Inject Js Script and Close Popup, are left out of the
  table, so the retrofit gives the Assign that saves their output a Reparo Task of its own.
- **Where:** `UiPathActivities.Outputs`, `XamlUiPathActivity.HasOutput`, `LiveUiPathActivity.HasOutput`
- **Why it was left:** XAML writes an output as it writes an input, so only a table can tell. The run's answer is older,
  and the UI log depends on it.
- **Paying it off:** Have both adapters ask the table, once the UI log should call those activities actions.
- **Source:** [#85](https://github.com/TunixR/UiPathReparoBridge/issues/85)

### The retrofit's button uses an API UiPath doesn't support

- **What:** UiPath marks `RunWizardWithContainerAsync` "not yet stable and supported", so a Studio update could break
  the button. `reparo-retrofit` would still work.
- **Where:** `RetrofitWizard`, where CS0618 is turned off
- **Why it was left:** It is the only wizard call that gets the open file.
- **Paying it off:** Move to a supported call once UiPath has one.
- **Source:** [#78](https://github.com/TunixR/UiPathReparoBridge/pull/78)

### The retrofit's button doesn't know which file is open

- **What:** In a file that invokes itself, it leaves Instrumented off on that Reparo Subprocess, though the file gets a
  Reparo Process. With an unnamed outer Sequence, it names the Reparo Process after the file's class, which differs from
  the file's name if the file was renamed outside Studio.
- **Where:** `RetrofitWizard.AddBlocks`
- **Why it was left:** Studio doesn't tell a wizard which file is open. `reparo-retrofit` knows, and gets both right.
- **Paying it off:** Find the open file's path, for example by comparing it with the project's files.
- **Source:** [#78](https://github.com/TunixR/UiPathReparoBridge/pull/78)

### The designers build against an older engine than Studio's

- **What:** `System.Activities.Core.Presentation` is a 6.0.0 build from December 2023, older than the engine in Studio
  26.10. The compiler can't see what changed since.
- **Where:** `Reparo.UiPathBridge.Activities.csproj`
- **Why it was left:** No reason recorded. The designers work in Studio 26.10.
- **Paying it off:** Move to the version Studio ships, if UiPath publishes it, and look at each designer in Studio.
- **Source:** [#68](https://github.com/TunixR/UiPathReparoBridge/pull/68)

## Tests and build

### No test runs without UiPath.System.Activities

- **What:** In a project without that package, a Credential asset named for the Robot key can't be read at all. No test
  covers it.
- **Where:** `CredentialAsset.CanRead`, `ReparoProcess`, `SettingsTests`
- **Why it was left:** The unit tests load a stand-in for Get Credential, and the Bridge looks for it in every assembly
  that is loaded.
- **Paying it off:** Hand `CredentialAsset` the lookup, so that a test can make it find nothing.
- **Source:** [#55](https://github.com/TunixR/UiPathReparoBridge/pull/55)

### Nobody knows why CI's desktop drops input

- **What:** The CI runner's desktop sometimes ignores the mouse and keyboard for a few seconds. Each vision test first
  moves the pointer until the desktop reacts, for up to 30 s, which adds about 1 s to a test.
- **Where:** `Bench.WaitUntilTheDesktopTakesInput`
- **Why it was left:** The cause wasn't found, and the Windows machine no longer reproduces it.
- **Paying it off:** Find the cause. The wait's failure message names the program that holds the foreground.
- **Source:** [#46](https://github.com/TunixR/UiPathReparoBridge/pull/46)

### Three performance rules of the analyzer are off

- **What:** CA1859, CA1861 and CA1870 flagged 13 places when the build moved to .NET 10.
- **Where:** `.editorconfig`
- **Why it was left:** To keep that change out of the code it didn't need to touch.
- **Paying it off:** Turn each rule on, and fix what it flags or note here why it stays off.
- **Source:** [#76](https://github.com/TunixR/UiPathReparoBridge/pull/76)
