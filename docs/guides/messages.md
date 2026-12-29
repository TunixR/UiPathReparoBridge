# Messages

What the Bridge's messages mean and what to do about each: the codes Studio shows on a block, why Reparo may never have
seen a failure, the warnings and errors in a job's logs, and the codes in a retrofit's report.

## In Studio

Studio checks the blocks each time you validate the file or the project, before each run, and when you publish. Each
message starts with a code, sits on the nearest Reparo block and names the UiPath activity at fault. Search this page
for the code.

- An **Error** stops the run and the publishing. The UiPath Robot checks again as a run starts, all but
  [RP-VAL-015](#rp-val-015), and doesn't start a workflow file with an Error.
- A **Warning** stops nothing. But `UiPath.Studio.CommandLine.exe publish` exits with 1 for a Warning too, though it
  publishes the package (Studio 26.10). A build script should check for the package.

The Workflow Analyzer is separate, and has none of these. Blocks and UiPath activities in a Comment Out get no message.

## Errors

### RP-VAL-001

**A UiPath activity is outside any Reparo Task.** Reparo gets no failure from it, and can't continue the run at it.

Put it in a Reparo Task. Only a card or another scope around Reparo Activities stays outside, and so do the UiPath
activities in the Catches and Finally of your own Try Catch around them. An empty card counts too: remove it, or put a
Reparo Activity in it.

### RP-VAL-002

**UiPath's own If, Switch, For Each, While, Do While, Parallel, Pick, Flowchart or State Machine is between Reparo's
blocks.** So is a Check App State with something in one of its arms. Reparo can't see which way the run goes there, and
can't continue inside it.

Use [Reparo If, Reparo Switch, Reparo For Each or Reparo While](building-a-process.md#branches-and-loops). Reparo has no
block that runs things in parallel: put them one after another. For Check App State, leave its arms empty, put it in a
Reparo Task, and give its result to a Reparo If.

### RP-VAL-003

**A card or another scope is inside a Reparo Activity**, or a Try Catch or Retry Scope is there around Reparo Tasks.

Put it around the Reparo Activity. For a card, see [Applications](applications.md#where-the-card-goes). A Sequence may
group Reparo Tasks inside a Reparo Activity.

### RP-VAL-004

**A block is outside a Reparo Process.** Without one, the Bridge does nothing.

Put the block in a Reparo Process.

### RP-VAL-005

**A Reparo Task or Reparo Subprocess is outside a Reparo Activity.**

Put it in one, next to the Tasks that reach the same part of the goal.

### RP-VAL-006

**A Reparo Process is inside another.**

Move the inner one to a workflow file of its own, and invoke that from a Reparo Subprocess with **Instrumented** on. See
[Other workflow files](building-a-process.md#other-workflow-files).

### RP-VAL-007

**A Reparo Activity is inside another.**

Put one after the other. If the inner one only groups Tasks, move its Tasks to the outer one.

### RP-VAL-008

**A Reparo block is inside a Reparo Task.** A Task holds only UiPath activities.

Move the block before or after the Task. Studio doesn't check a block in a Task any further, so more messages may show
once you have moved it.

### RP-VAL-009

**A UiPath activity in a Reparo Task holds other UiPath activities**, such as an If or a loop. Sequence, Try Catch and
Retry Scope may.

Give each action a Reparo Task of its own, and branch or loop between them with Reparo's blocks. If the activity only
works out a value and touches no application, an expression or Invoke Code can do the same.

### RP-VAL-010

**A Use Application/Browser card, or another scope that opens an application, is inside a Reparo Task.** The card would
close its application before Reparo sees the failure.

Put it around the Reparo Activity. See [Applications](applications.md#where-the-card-goes).

### RP-VAL-011

**An Invoke Workflow File is inside a plain Reparo Task.**

Put it in a [Reparo Subprocess](building-a-process.md#other-workflow-files) of its own.

### RP-VAL-012

**A Reparo Subprocess holds something other than one Invoke Workflow File**, or nothing.

Leave only the Invoke Workflow File in it, with no Sequence around it. Put anything else in Reparo Tasks before or
after.

### RP-VAL-013

**UiPath's own Break or Continue is in a Reparo Process, outside any UiPath loop.** It acts only on UiPath's loops.

Use Reparo Break or Reparo Continue, between Tasks and not inside one. UiPath's own are fine in a UiPath loop, which may
be in the Catches and Finally of your own Try Catch around Reparo Activities.

### RP-VAL-014

**A Reparo Break or Reparo Continue is outside a Reparo loop.**

Put it inside the Reparo For Each or Reparo While it should act on, or remove it.

### RP-VAL-015

**Instrumented doesn't match the invoked file.** The file has a Reparo Process and Instrumented is off, or it has none
and Instrumented is on.

Do what the message says. Choosing the file again in the Invoke Workflow File sets it too.

### RP-VAL-016

**A Reparo If or Reparo While has no Condition, or a Reparo Switch has no Expression.**

Write one.

### RP-VAL-017

**A Reparo For Each can't use its Over.** It is blank, it isn't the name of a Variable declared on the Reparo Process,
or that Variable is neither a list nor an array.

Write only the name of such a Variable, in the same upper and lower case as Data Manager has it. To loop over the result
of an expression, first give it to a Variable in a Reparo Task.

### RP-VAL-018

**A Reparo For Each can't use its Item.** It is blank, it isn't the name of a Variable declared on the Reparo Process,
or that Variable's type can't hold the list's items.

Write only the name of a Variable that can: one with the type of the items, or with a type that fits those in this list.

## Warnings

### RP-VAL-019

**More than one action in a Reparo Task may succeed.** If two do, the Task fails with a Process bug, and Reparo never
gets it.

Give each action a Reparo Task of its own. A fallback in a Catch gets no warning when the action it replaces comes last
in the Try: nothing can fail after that action has succeeded. See
[One action per Task](building-a-process.md#one-action-per-task).

### RP-VAL-020

**A Classic UiPath activity has ContinueOnError on.** The Bridge can't tell whether it failed, so Reparo never sees the
failure, and the UI log never shows the activity.

Turn ContinueOnError off, unless the step really is optional. If it is, give it a Reparo Task of its own.

### RP-VAL-021

**A UiPath activity that uses the screen is in a Finally inside a Reparo Task.** The Finally runs while Reparo looks at
the screen, and may change it under Reparo.

Move it to a Reparo Task of its own, after this one.

### RP-VAL-022

**A Secret Task uses a Variable that Reparo gets in plain text.** The Task's own text is masked, but the Variable's
value goes with every failure.

Fetch the secret in the Task that types it, and keep it in a SecureString. See [Secrets](secrets.md).

### RP-VAL-023

**The invoked file's path is an expression**, so Studio can't tell whether the file has a Reparo Process.

Set **Instrumented** yourself. When every file the path may give has a Reparo Process, turn it on. The warning stays,
and the Workflow Analyzer has one about the same path, SY-USG-015.

### RP-VAL-024

**An invoke is Isolated, and Instrumented is off.** No failure in the file goes to Reparo.

Turn **Isolated** off, or give the file its own Reparo Process and turn **Instrumented** on. See
[Isolated](building-a-process.md#isolated).

### RP-VAL-025

**A Variable on the Reparo Process has a type that can't leave the run.** Reparo doesn't get its value and can't change
it, and a Task that starts again finds it as the failed one left it.

Declare it in a narrower scope if Reparo doesn't need it, or use one of the
[types Reparo can get](building-a-process.md#variables). A SecureString gets no warning, because it is meant to stay.

### RP-VAL-026

**A block holds nothing**, in any of its arms.

Fill it or remove it. One empty arm in a Reparo If or Reparo Switch is fine.

### RP-VAL-027

**Blocks come after a Reparo Break or Reparo Continue** in the same arm, so they never run.

Remove them, or put the Reparo Break or Reparo Continue in a Reparo If.

### RP-VAL-028

**Studio couldn't check the block for the codes the message lists.** Reading one of the UiPath activities failed, which
can happen with one from another package.

Look up those codes on this page, and check the block for them yourself. The other codes were checked.

## Reparo never saw my failure

Search the job's logs for `[Reparo.`, and look for the first of these that fits:

| What the log shows | Why | What to do |
| --- | --- | --- |
| No line from the Bridge | The run never entered a Reparo Process, or stopped before it | Check that the job runs the version you published, and that the failure is inside the Reparo Process |
| `No failure will go to Reparo: ...` | A setting is missing or can't be used | Fix the setting it names. See [A bad setting](install-and-settings.md#a-bad-setting) |
| `Not handed to Reparo: it is a Process bug`, or `it is an Infrastructure failure` | It wasn't a UI failure | See [Which failures are UI failures](failures.md#which-failures-are-ui-failures). A wrong screen needs a UiPath check that throws, not your own Throw |
| `Not handed to Reparo: Activity '...' is not recoverable`, or `the Task is not recoverable` | Recoverable is off | Turn it on, or correct its expression. See [Recoverable](failures.md#keeping-a-failure-from-reparo-recoverable) |
| `Not handed to Reparo: the run already had its one Recovery` | It was the run's second UI failure | Reparo gets one failure per run. A retried Transaction is a new run |
| `Not handed to Reparo: the run of a file it invoked already had it` | The file has its own Reparo Process, and its run dealt with the failure | Look at that run's lines, just above |
| `Not handed to Reparo: the file it invokes recovers its own failures` | Instrumented is on, and the failure came from outside any Reparo Process in the file | Turn Instrumented off if the file has no Reparo Process |
| `Not handed to Reparo: an Isolated invoke hides ...` | The file is Isolated and has no Reparo Process | Turn Isolated off, or give the file a Reparo Process. See [Isolated](building-a-process.md#isolated) |
| `Not handed to Reparo: the job is stopping` | Someone stopped the job first | Nothing: Reparo gets no failure after a Stop |
| `UI failure handed to Reparo`, then a Warning or Error | The Bridge tried, and Reparo couldn't be reached or refused it | See [In the logs](#in-the-logs) |
| Only `The run ended: local` | The failure was outside every Reparo Task, such as in a condition or an open card | Move what failed into a Reparo Task, if it can be |
| `The run ended: completed` | Something resolved the failure before Reparo | See below |

These resolve a failure before Reparo gets it, and the Bridge logs nothing about them:

- **ContinueOnError** on the UiPath activity. It then never fails.
- **A Try Catch or Retry Scope inside the Task.** Move the Try Catch outside the Reparo Activity to let Reparo try
  first.
- **The Global Exception Handler.** Ignore, Abort and a Retry that succeeds keep the failure from Reparo. Return
  Continue.
- **Healing Agent**, which found the element another way. Nothing is wrong then.

## In the logs

These are the Bridge's Warnings and Errors, by the tag they start with. Each ends with the ids it concerns, such as
`(case_id=...)`. `N` and `...` stand for what changes. See [Orchestrator and logs](orchestrator-and-logs.md) for the
other lines.

### `[Reparo.run]`

| Level | Text | What it means, and what to do |
| --- | --- | --- |
| Error | `No failure will go to Reparo: ...` | A setting is missing or can't be used, there is no Robot key, or its Credential asset can't be read. The run goes on without Reparo. See [A bad setting](install-and-settings.md#a-bad-setting) |
| Error | `The run ended: ...` | The run failed, and the outcome says how. See [What a job's logs show](orchestrator-and-logs.md#what-a-jobs-logs-show) |
| Warning | `Reparo can't see or change these Variables: ...` | They have types that can't leave the run. See [RP-VAL-025](#rp-val-025) |
| Warning | `The UI log misses a UiPath activity that couldn't be read: ...` | Reparo won't know this activity ran. The run isn't affected |
| Warning | `Reparo's Continuation takes the ... arm of '...', which its condition doesn't pick`, or `its expression` | Reparo's choice wins over the condition, and the run goes on there. See [When an action fails](building-a-process.md#when-an-action-fails) |
| Warning | `Reparo's Continuation takes pass N of '...', which its condition doesn't pick` | The same, for a Reparo While |

### `[Reparo.recovery]`

| Level | Text | What it means, and what to do |
| --- | --- | --- |
| Error | `Reparo rejected the Robot key (HTTP 403)` | The key is wrong or was revoked. Ask whoever manages Reparo's Robot keys for a new one |
| Error | `Reparo rejected the payload (...)` | With `UNSUPPORTED_CONTRACT_VERSION`, the Reparo server and the Bridge don't fit: update the older one. Any other code is a fault in the Bridge: report it |
| Warning | `Could not connect to Reparo (...); retrying in N s (attempt N of N)` | No connection yet. Nothing to do if a later attempt connects |
| Warning | `Could not connect to Reparo (...) in N attempts` | The Bridge gave up. Check the Reparo URL, the network and the server |
| Warning | `Reparo dropped the connection before ending the Recovery`, `Reparo closed the connection before ending the Recovery`, or `Reparo dropped the connection before it got the abort` | The connection was lost in the middle. The run gets the original exception. Check the network and the server |
| Warning | `Reparo ended the Recovery with error ...` | Something failed in Reparo. Its own logs say what |
| Warning | `Reparo was silent for N s; ending the Recovery` | The server stopped answering, for as long as the Silence timeout in the [settings](install-and-settings.md) allows. Check the network and the server |
| Warning | `the Recovery deadline of N s passed; ending the Recovery` | The repair took longer than the Recovery deadline in the [settings](install-and-settings.md) allows |
| Warning | `Orchestrator stopped the job; ending the Recovery`, or `Orchestrator killed the job; ending the Recovery` | Someone stopped or killed the job. The same with `before Reparo got the failure` means the Recovery hadn't started |
| Warning | `the screen is locked or on a secure desktop; ending the Recovery` | Reparo can't act on such a screen. See [The session](robot-machine.md#the-session) |
| Warning | `the Windows session is disconnected; ending the Recovery` | Someone closed the remote desktop. See [The session](robot-machine.md#the-session) |
| Warning | `input goes to the ... desktop, not Default; ending the Recovery` | A screen saver or another secure screen is in front. See [The session](robot-machine.md#the-session) |
| Warning | `Reparo did not recover the UI` | Reparo tried and gave up. Your handlers get the original exception |
| Warning | `Reparo's Continuation can't be followed: ...` | Reparo named a Task, a loop pass or a value this run can't take. The run gets the original exception |
| Warning | `Reparo sent a done the Bridge can't read`, or `Reparo sent a message the Bridge doesn't know (...); skipped` | The Reparo server may be newer than the Bridge |
| Warning | `No Recovery: ...` | The Bridge itself failed. The run gets the original exception. Report it, with the type the line names |
| Warning | `The Process model is bpmn, not xaml: ...` | Reparo got a simpler description of the Process. See [What Reparo reads of your workflow file](building-a-process.md#what-reparo-reads-of-your-workflow-file) |
| Warning | `The file Subprocess '...' invokes ...` | Instrumented doesn't match the file. See [RP-VAL-015](#rp-val-015) |
| Warning | `Reparo sees only ..., one of this machine's N monitors` | An application on another monitor is out of Reparo's sight. See [What Reparo sees](robot-machine.md#what-reparo-sees) |
| Warning | `The screen could not be captured, so Reparo gets no screenshot` | Usually the session is locked or disconnected. See [The session](robot-machine.md#the-session) |
| Warning | `The ... Modality could not release what it held: ...` | A key or mouse button may still be down. Press and release it on the machine |

### `[Reparo.report]`

| Level | Text | What it means, and what to do |
| --- | --- | --- |
| Warning | `report_result for Recovery ... failed: ...` | Reparo doesn't know how the run ended. The run itself isn't affected |

## In a retrofit report

**Add Reparo blocks** and `reparo-retrofit` start each line of their report with a code and what it asks of
you. See [Retrofitting an existing workflow](retrofitting.md).

### RP-RET-001

**The file can't be read as a workflow file.** The message says why, with the line when its XML is wrong.
It is left alone.

Check the path. If Studio can't open the file either, repair it first.

### RP-RET-002

**The file is outside the project's folder.** There is no copy.

Run `reparo-retrofit` on the project the file belongs to.

### RP-RET-003

**A copy is there already,** and it is never overwritten.

Move it away, or name another folder with `--out`.

### RP-RET-004

**The file already has Reparo blocks.** It is left alone.

Add what is missing [by hand](building-a-process.md).

### RP-RET-005

**The file starts with a Flowchart or a State Machine.** No block can replace one, so the file is left alone.

Rebuild it with Sequences, Ifs and loops, and retrofit it again.

### RP-RET-006

**The file has no UiPath UI activity.** Reparo repairs only UI failures, so the file is left alone.

Do nothing. A Reparo Subprocess can invoke the file as it is.

### RP-RET-007

**No Reparo block can do what a UiPath activity does,** such as a Parallel, a Pick, an Else If, a Check App State with
something in its arms, or a loop with MaxIterations. It stays as it was, and Studio marks it
([RP-VAL-002](#rp-val-002)).

[Rebuild it](retrofitting.md#rebuild-by-hand).

### RP-RET-008

**A card or another scope has nothing to put in blocks.** It stays as it was, and Studio marks it
([RP-VAL-001](#rp-val-001)).

Remove it, or put a Reparo Activity in it.

### RP-RET-009

**A Break or Continue is in something that stays as it was:** a branch in a Catch or Finally, or an activity with no Reparo
block. The loop it leaves is a Reparo loop now, and a UiPath Break can't leave it. Studio marks it
([RP-VAL-013](#rp-val-013)), and UiPath adds an Error of its own, that it "can only be placed inside a loop". Both go when you
rebuild it.

In a Catch, set a Variable, and test it in a Reparo If with a Reparo Break after the Try Catch. Elsewhere, rebuild what
holds it.

### RP-RET-010

**A Try Catch or Retry Scope is around more than one Reparo Task can hold.** It stays around Reparo Activities, with
Recoverable off in them, so Reparo gets none of their failures.

Turn Recoverable on if Reparo should try first. See
[Try Catch and Retry Scope](retrofitting.md#try-catch-and-retry-scope).

### RP-RET-011

**A Variable has a new name,** because another one on Reparo Process has its name. The expressions that use it have the new
name too.

Give it a better name in Studio.

### RP-RET-012

**A UiPath activity had a setting that its Reparo block doesn't have,** such as the ColumnNames of a For Each Row.

If the process needs what it did, do it with an activity of its own.

### RP-RET-013

**The path of an invoked file is an expression,** so the retrofit can't tell whether the file has a Reparo Process.
Instrumented is off.

Turn it on if the file has one. See [Other workflow files](building-a-process.md#other-workflow-files).

### RP-RET-014

**A SecureString Variable is on Reparo Process.** A repair may continue the run past the Task that filled it, and it is
then empty.

Get the secret again in each Reparo Task the message names. See
[SecureString Variables](retrofitting.md#securestring-variables).

### RP-RET-015

**A UiPath UI activity has ContinueOnError on,** so Reparo may never see it fail. The setting stays as it was.

Turn it off where a failure matters.

### RP-RET-016

**The blocks need names.** The message counts the made-up ones, which end in `(retrofit)`.

Name each Reparo Activity and Reparo Task for what it does.

### RP-RET-017

**Recoverable is on wherever no other line says it is off.**

Turn it off where Reparo must not act. See [Recoverable](failures.md#keeping-a-failure-from-reparo-recoverable).

### RP-RET-018

**Secret is yours to set.** The message names the Reparo Tasks with a name that looks like a secret. One that types secure
text is secret already.

Turn it on for each Task that types or reads what Reparo mustn't have. See [Secret Tasks](secrets.md#secret-tasks).

### RP-RET-019

**The file has arguments, and Reparo never gets one.**

If Reparo should see a value, give Reparo Process a Variable that starts with it.

### RP-RET-020

**How many blocks the file has now.** There is nothing to do.

### RP-RET-021

**A named Sequence is gone,** because it held a card or another scope, which goes around Reparo Activities and not in one.
What it held is where it was.

There is nothing to do, but its name is lost: give the Reparo Activities that were in it names that say as much.

### RP-RET-022

**A Variable moved onto Reparo Process, and an Assign gives it its first value** each time its old scope starts, as UiPath
did.

There is nothing to do.

### RP-RET-023

**Two Variables with the same name and type are one now.** Their scopes never ran at the same time, so neither sees the
other's value.

There is nothing to do.

### RP-RET-024

**A Reparo For Each goes over a new Variable,** which an Assign fills just before the loop. Yours went over an expression
or a table's rows, and Reparo needs a Variable.

There is nothing to do.

### RP-RET-025

**Assigns count the passes of a For Each,** because yours had a CurrentIndex and a Reparo For Each has none. One before the
loop sets the Variable to -1, and one at the start of each pass adds 1.

There is nothing to do. When the list is empty, the Variable is -1 after the loop.

### RP-RET-026

**A Reparo For Each goes over the rows of a DataTable,** in Variables that Reparo can't see or change, because a DataRow
can't leave the run. Studio warns about them too ([RP-VAL-025](#rp-val-025)).

If Reparo needs to know which row it is at, such as to find it on the screen again, put what tells it apart in a Variable
of a [type Reparo can get](building-a-process.md#variables) at the start of the loop.
