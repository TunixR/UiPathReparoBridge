# Technical debt

Shortcuts, known limits and deferred fixes that we know about and left for now.

Work that has an open ticket in this repo isn't repeated here, and neither are the features only the Playwright Bridge
has: those are the parity gaps in [`.github/release-notes.md`](.github/release-notes.md).

## Secrets

### A password typed as plain text can still reach Reparo

- **What:** A Task that types plain text into a password field becomes Secret only once the Bridge has read the field.
  If it can't read it, Reparo gets the password in `input`. If the run fails before that Task, Reparo gets a password
  written in the workflow file.
- **Where:** `TaskEvent.NoticePasswordField`, `ElementState.Read`, `XamlModel.MaskSecrets`
- **Why it was left:** Only the running application says that a field holds a password. The guide tells authors to type
  secure text there.
- **Paying it off:** Read the fields listed in [Some element states can't be read](#some-element-states-cant-be-read).
  For the workflow file, find password fields before the run, for example with a validation rule that reads the target.
- **Source:** [#75](https://github.com/TunixR/UiPathReparoBridge/pull/75),
  [#50](https://github.com/TunixR/UiPathReparoBridge/issues/50)

### A field that shows `***` counts as a password field

- **What:** `***` is both the mask and the sign that a field holds a password. A Task that types into an ordinary field
  showing exactly `***` becomes Secret, and Reparo has less to repair it with.
- **Where:** `ElementState.Read`, `TaskEvent.NoticePasswordField`
- **Why it was left:** It is rare, and it hides too much rather than too little.
- **Paying it off:** Have `ReadElementState` return a type that says "password field" apart from the text.
- **Source:** [#75](https://github.com/TunixR/UiPathReparoBridge/pull/75)

### The Observation isn't masked

- **What:** In the screenshot, Reparo sees all that the screen shows during a Recovery, also in a Secret Task.
- **Where:** `VisionModality.Observe`
- **Why it was left:** The spec says so, and the Playwright Bridge has the same gap. The guide tells authors to turn
  `Recoverable` off while a private screen shows.
- **Paying it off:** [ReparoHome#86](https://github.com/TunixR/ReparoHome/issues/86), for both Bridges. It may need a
  change to the robot contract.
- **Source:** [#60](https://github.com/TunixR/UiPathReparoBridge/pull/60)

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

### Some element states can't be read

- **What:** Reparo gets `[Previous state unavailable]` or `[Current state unavailable]` for:
  - a selector written as an expression, before the action;
  - a Classic selector inside a window or browser scope, such as Attach Window, before and after the action;
  - a Modern target that UiPath finds by fuzzy or image search, before the action;
  - an element whose `aastate` can't be read.
- **Where:** `LiveUiPathActivity.SearchSelector`, `ElementState.Read`
- **Why it was left:** An expression has no value until the UiPath activity runs, a Classic selector in a scope starts
  below the window, and the Bridge looks elements up only by their strict selector. An element without `aastate` might
  be a password field, so its text is never read.
- **Paying it off:** For Classic, look the selector up inside the element its scope found. For fuzzy and image targets,
  search as UiPath does, within the 500 ms limit. The expression needs its value before the UiPath activity runs, and
  the `aastate` case another sure sign that the field holds no password.
- **Source:** [#19's comment](https://github.com/TunixR/UiPathReparoBridge/issues/19#issuecomment-7619560859)

### A state read that times out keeps running

- **What:** After 500 ms the run goes on without the state, but the read isn't stopped. One that never answers keeps its
  thread until the Windows process ends.
- **Where:** `UiTracker.StateOf`
- **Why it was left:** UiPath's `UiElement` can't be cancelled. Each read has a thread of its own, so a stuck one
  doesn't take a thread the run needs.
- **Paying it off:** Read in a Windows process that can be ended, or stop reading states in a run after one gets stuck.
- **Source:** [#51](https://github.com/TunixR/UiPathReparoBridge/issues/51),
  [#68](https://github.com/TunixR/UiPathReparoBridge/pull/68)

### `errored_act` doesn't say which element failed

- **What:** The payload names the failed UiPath UI activity's type and input, but not its `ui_element_target` and
  `ui_group`, which each `ui_log` entry has.
- **Where:** `Payload.Of`
- **Why it was left:** The contract's `errored_act` has no such fields.
- **Paying it off:** Add both to the contract, in the backend and FakeReparo first. Then keep the target and the group
  in `Attempt` and send them.
- **Source:** [#51](https://github.com/TunixR/UiPathReparoBridge/issues/51)

### A Classic UiPath activity with ContinueOnError never shows in the UI log

- **What:** Reparo isn't told about its action, even when it succeeded.
- **Where:** `UiPathActivities.NeverTellsItsFailure`, `TaskEvent.Logged`
- **Why it was left:** UiPath closes it as a success either way, and it outputs no element that would tell. RP-VAL-020
  warns the author.
- **Paying it off:** Another sign that a Classic UiPath activity failed. None is known.
- **Source:** [#48](https://github.com/TunixR/UiPathReparoBridge/pull/48),
  [#49](https://github.com/TunixR/UiPathReparoBridge/issues/49)

### The `xaml` model may hold data only the designer uses

- **What:** `IconBase64`, `InformativeScreenshot` and `DesignTimeRectangle` stay in the Process model, and make it
  larger.
- **Where:** `XamlModel.DesignerOnly`
- **Why it was left:** They look designer-only, but they aren't on the list agreed in
  [ReparoHome#64](https://github.com/TunixR/ReparoHome/issues/64), and no UiPath documentation was found that says so.
- **Paying it off:** Decide whether they tell Reparo anything. If not, add them to `DesignerOnly`, with a test.
- **Source:** [#53](https://github.com/TunixR/UiPathReparoBridge/pull/53)

## The run

### Reparo can't see a DataTable's rows in a loop

- **What:** A For Each Row that the retrofit turns into a Reparo For Each keeps its rows in Variables Reparo can neither
  see nor change.
- **Where:** `VariablesCodec.CanCarry`; the retrofit's report says so in RP-RET-026
- **Why it was left:** A DataRow can't be written as JSON and read back without its DataTable. The report asks the
  author to check each loop.
- **Paying it off:** Send a DataRow as its columns and values, and write what Reparo returns into the row it came from.
- **Source:** [#77](https://github.com/TunixR/UiPathReparoBridge/pull/77)

### A Decimal that Reparo changes loses digits

- **What:** It comes back with about 15 digits. One that Reparo doesn't change keeps them all.
- **Where:** `VariablesCodec.Read`
- **Why it was left:** Reparo reads a Decimal as a double. The guide says so.
- **Paying it off:** The backend would have to keep the number as it was written.
- **Source:** [#52](https://github.com/TunixR/UiPathReparoBridge/pull/52)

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

### After a failed Recovery, UiPath blames the Reparo Task

- **What:** The exception is the same object, but its `Source` and UiPath's error trace name the Reparo Task and not the
  UiPath activity that failed. REFramework writes that source in its log and in the queue item.
- **Where:** `ReparoBlock.ScheduleNext`, `ReparoBlock.HoldFailure`
- **Why it was left:** Workflow keeps the source only of an exception nobody catches. The Bridge catches it so that the
  wait for Reparo doesn't hold the workflow's thread.
- **Paying it off:** A way to wait for Reparo without catching the exception. None is known.
- **Source:** [#42](https://github.com/TunixR/UiPathReparoBridge/pull/42),
  [#79](https://github.com/TunixR/UiPathReparoBridge/pull/79)

### The Global Exception Handler misses the levels a Bridge block schedules

- **What:** It never runs for a UiPath activity directly in a Task's Body, for the Task, or for a Reparo Activity or a
  card directly in a Reparo Process. A Reparo Activity inside a card does get a call, because the card's Sequence is
  UiPath's.
- **Where:** `ReparoBlock.Schedule`
- **Why it was left:** UiPath calls the handler at each level scheduled without a fault callback, and a Retry there
  would run a block again without the Bridge knowing.
- **Paying it off:** UiPath would have to let a block call the handler without offering Retry. Until then, authors put
  the UiPath activities in a Sequence, as the guide says.
- **Source:** [#45](https://github.com/TunixR/UiPathReparoBridge/pull/45)

### A Continuation to an earlier Activity's Task in the same card runs the card again

- **What:** A card that opened its application closes it and opens it again, and loses what Reparo repaired.
- **Where:** `Run.StepFor`; the card and the Sequence in it are UiPath's
- **Why it was left:** The spec accepts it. The Bridge can't move a UiPath Sequence back to an earlier child.
- **Paying it off:** A block that holds the card's Activities and can enter any of them again, as a Reparo loop or
  choice around them does today.
- **Source:** [#59](https://github.com/TunixR/UiPathReparoBridge/pull/59)

### Most UI failures in an Isolated file without a Reparo Process never reach Reparo

- **What:** The Bridge refuses each one that UiPath rebuilt as it left the file. UiPath sometimes keeps a Classic one
  whole, and that one is handed over.
- **Where:** `FailureTypes` (`CrossedIsolated`), `Run.RefusalOf`
- **Why it was left:** UiPath rebuilds most exceptions as they leave the file's own Windows process and drops their
  `Data`, so the Bridge can't tell whether Reparo already had the failure. RP-VAL-024 warns the author.
- **Paying it off:** Carry the mark another way than in the exception's `Data`.
- **Source:** [#67](https://github.com/TunixR/UiPathReparoBridge/pull/67)

### A wrong Instrumented can go unnoticed

- **What:** With Instrumented on for a file that has no Reparo Process, no UI failure in the file reaches Reparo. When
  the file's path is an expression, Studio can't compare the two. The run warns only once a UI failure leaves the file,
  and not when an Isolated invoke rebuilt it.
- **Where:** `Run.ContradictionOf`, `ValidationRules.InstrumentedAgainstItsFile`
- **Why it was left:** The invoked file doesn't tell the outer run whether it has a Reparo Process. RP-VAL-023 asks the
  author to set Instrumented by hand.
- **Paying it off:** Look for a Reparo Process in the file before the invoke, once its path has a value.
- **Source:** [#67](https://github.com/TunixR/UiPathReparoBridge/pull/67),
  [#31's comment](https://github.com/TunixR/UiPathReparoBridge/issues/31#issuecomment-7940511248)

### Stop and Kill were never seen on an Unattended job

- **What:** Both were tried on Attended jobs only.
- **Where:** `ShouldStop`, `ReparoProcess`; the guide's `orchestrator-and-logs` page says so
- **Why it was left:** The tenant's `Shared` folder has no Unattended runtime.
- **Paying it off:** Try both on a tenant with one, and correct the guide.
- **Source:** [#65](https://github.com/TunixR/UiPathReparoBridge/pull/65)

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

### No release ships `reparo-retrofit`

- **What:** Authors have to build it from this repository.
- **Where:** `Reparo.UiPathBridge.Retrofit.csproj` (`IsPackable` is false), `.github/workflows/ci.yml`, the guide's
  `retrofitting` page
- **Why it was left:** The release pipeline ([#35](https://github.com/TunixR/UiPathReparoBridge/issues/35)) packs only
  the Bridge.
- **Paying it off:** Choose how to ship it, such as a .NET tool or a file on the GitHub Release, and add it to CI and
  the guide.
- **Source:** [#72](https://github.com/TunixR/UiPathReparoBridge/pull/72),
  [#77](https://github.com/TunixR/UiPathReparoBridge/pull/77)

### The designers build against an older engine than Studio's

- **What:** `System.Activities.Core.Presentation` is a 6.0.0 build from December 2023, older than the engine in Studio
  26.10. The compiler can't see what changed since.
- **Where:** `Reparo.UiPathBridge.Activities.csproj`
- **Why it was left:** No reason recorded. The designers work in Studio 26.10.
- **Paying it off:** Move to the version Studio ships, if UiPath publishes it, and look at each designer in Studio.
- **Source:** [#68](https://github.com/TunixR/UiPathReparoBridge/pull/68)

### The icons were never looked at in Studio's dark theme

- **What:** They may be hard to see there.
- **Where:** the designers in `src/Reparo.UiPathBridge.Activities/Designers`
- **Why it was left:** No reason recorded.
- **Paying it off:** Open Studio in the dark theme, and fix what doesn't show.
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
