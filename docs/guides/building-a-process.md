# Building a process

You mark up a workflow file with Reparo's blocks. The UiPath activities inside them run as they did before.

| Block | What it holds |
| --- | --- |
| Reparo Process | The whole process |
| Reparo Activity | The Tasks that together reach one part of the goal |
| Reparo Task | One action on an application, with the checks around it |
| Reparo Subprocess | One Invoke Workflow File, which runs another workflow file |
| Reparo If | Two arms, Then and Else; the run takes one of them |
| Reparo Switch | One arm per case, and a Default; the run takes one of them |
| Reparo For Each | Blocks that run once for each item of a list |
| Reparo While | Blocks that run again while a condition holds |
| Reparo Break | Nothing; it leaves the loop around it |
| Reparo Continue | Nothing; it starts the next pass of the loop around it |

```
Reparo Process "Approve a spending request"
  Reparo Activity "Open the request"
    Reparo Task "Show the pending requests"
      Click 'Pending'
    Reparo Task "Open the first request"
      Check App State 'List loaded'
      Click 'First row'
  Reparo Activity "Approve the request"
    Reparo Task "Write the reason"
      Type Into 'Reason'
    Reparo Task "Confirm the approval"
      Click 'Approve'
```

Activities run in order, and so do the Tasks inside each one. To branch or loop, see
[Branches and loops](#branches-and-loops). Each time a Task runs is one Event of it, so a Task inside a loop has
one Event per pass.

## In Studio

The blocks are in the Activities panel, under **Reparo**. Drag them onto the canvas, or into a block's drop zone. In the
gap above or below a block, the one you drop goes there. A Reparo Process comes with a Reparo Activity and a Reparo Task
inside:

![The Reparo blocks in the Activities panel, and a Reparo Process just dropped on the canvas](images/reparo-process-dropped.png)

Badges under a block's name show its key settings, so you can read a Process without opening Properties:

![Two Reparo Activities, the second in a Reparo For Each, with their badges](images/process-with-badges.png)

| Block | Badge | Meaning |
| --- | --- | --- |
| Reparo Process | Case id: from the run | CaseId is blank. Otherwise the badge has its expression. See [Case id](#case-id) |
| | 5 Variables | How many Variables it declares |
| | 1 kept live | How many of them stay in the run. See [Variables](#variables) |
| Reparo Activity | Recovery task: ... | Its RecoveryTask. See [Recovery task](#recovery-task) |
| Reparo Activity, Reparo Task, Reparo Subprocess | Not recoverable, or Recoverable when ... | Recoverable is off, or an expression decides. On, the default, has no badge |
| Reparo Task, Reparo Subprocess | Secret | Secret is on. See [Secrets](secrets.md#secret-tasks) |
| | Secret: types secure text | Secret is off, but the Task is Secret all the same |
| Reparo Subprocess | Instrumented: its own run, or Uninstrumented: this Task's failure | See [Other workflow files](#other-workflow-files) |
| Reparo While | Checks before each pass, or Checks after each pass | CheckFirst is on, or off |
| Reparo Break, Reparo Continue | Leaves ..., or Next pass of ... | The loop it acts on |

### Checks

Studio checks the blocks each time you validate, before each run, and when you publish: how they nest, their settings,
and mistakes that would keep a failure from Reparo. Its message sits on the Reparo block and starts with a code, such as
`RP-VAL-005`. An Error stops the run and the publishing, and a Warning doesn't. [Messages](messages.md) says what each code
means and what to do.

These checks are not the Workflow Analyzer's, which run only when you ask for them.

## Nesting

- A Reparo Task goes in a Reparo Activity, and a Reparo Activity in a Reparo Process. No Reparo Process goes
  inside another, and no Reparo Activity either.
- A Reparo Subprocess goes wherever a Reparo Task does. See [Other workflow files](#other-workflow-files).
- Reparo If, Reparo Switch, Reparo For Each, Reparo While, Reparo Break and Reparo Continue go between Activities,
  or between Tasks inside an Activity. They may hold each other, at any depth, but never go inside a Reparo Task.
- A UiPath scope, such as a Use Application/Browser card, goes around Reparo Activities. Don't put one inside
  a Reparo Activity or a Reparo Task. See [Applications](applications.md).
- Your own Sequence, Try Catch or Retry Scope may go around Reparo Activities too. The Catches and Finally of that
  Try Catch may hold UiPath activities outside any Reparo Task. Inside a Reparo Activity, only a Sequence may group
  Tasks.
- UiPath's own If, Switch, loops, Parallel, Pick, Flowchart and State Machine don't go around the blocks. See
  [Branches and loops](#branches-and-loops).
- A Reparo Task holds only UiPath activities that have no body of their own. A Sequence may group them, and
  a Try Catch or Retry Scope may wrap them.

```
Reparo Process "Approve a spending request"
  Use Application/Browser 'Spending'
    Reparo Activity "Open the request"
      Reparo Task "Open the first request"
        Retry Scope
          Click 'First row'
```

## Branches and loops

Use Reparo If, Reparo Switch, Reparo For Each and Reparo While, not UiPath's If, Switch, For Each, While and Do
While, to branch or loop between Tasks. Reparo sees them, so it can continue the run at any Task in any pass of a
loop.

```
Reparo Process "Approve the spending requests"
  Reparo Activity "Open the requests"
    Reparo Task "Show the pending requests"
  Reparo For Each "Each request"                Over: requests  Item: request
    Reparo Activity "Review the request"
      Reparo Task "Open the request"
      Reparo For Each "Each line"               Over: lines  Item: line
        Reparo Task "Check the line"
      Reparo If "Over budget?"                  Condition: total > budget
        Then:
          Reparo Task "Escalate the request"
        Else:
          Reparo Task "Approve the request"
```

**Reparo If** runs its Then arm when its Condition is True, and its Else arm when it is False. Either arm may be
empty.

**Reparo For Each** runs its Body once for each item of a list, in order:

- **Over** names the list and **Item** the variable that holds each item. Both are Variables declared on Reparo
  Process (see [Variables](#variables)): write just the Variable's name in each, such as `requests` and `request`.
  Studio marks anything else as an Error. An Over that holds no list as the run gets there is a Process bug.
- Each pass reads the list again. If a Task adds an item to it, the loop also runs for that item.
- The first pass is pass 0. In the log and in what Reparo gets, each Event of a Task inside loops has one `#` and a
  pass for each loop around it, outermost first: "Check the line #1#0" is the first line of the second request.

**Reparo Switch** runs the case whose value equals its Expression, and its Default when no case does. Like UiPath's
Switch, it has a type for its values, such as String or Int32: Studio asks for it when you drop the block. **Add case**
adds an arm for a value. Any case, and the Default, may be empty.

**Reparo While** runs its Body again while its Condition is True:

- With **CheckFirst** on (the default), it checks the Condition before each pass, as UiPath's While does, and may
  run no pass at all.
- With **CheckFirst** off, it checks the Condition after each pass, as UiPath's Do While does, and always runs at
  least one.
- Its passes count from 0, as a Reparo For Each's do.

```
Reparo Process "Work the queue"
  Reparo Activity "Work the queue"
    Reparo While "Requests left?"               Condition: queue.Count > 0
      Reparo Task "Open the next request"
      Reparo If "Already approved?"             Condition: status = "Approved"
        Then:
          Reparo Continue
      Reparo Switch "Request type?"             Expression: type
        Case "Purchase":
          Reparo Task "Approve the purchase"
        Default:
          Reparo Task "Send to review"
      Reparo If "Out of budget?"                Condition: budget <= 0
        Then:
          Reparo Break
    Reparo Task "Close the queue"
```

**Reparo Break** leaves the innermost Reparo For Each or Reparo While around it, and the run goes on after that loop.
**Reparo Continue** ends the pass it is in, and the loop goes on as at the end of a pass: a Reparo For Each takes the
next item, and a Reparo While checks its Condition. Both act only on Reparo loops: a Reparo If or Reparo Switch
between them and their loop doesn't stop them. The blocks in between complete without running anything more, and
UiPath scopes on the way, such as a card, close as they normally do. Neither is a Task, so Reparo doesn't see them in
the UI log.

Use Reparo Break and Reparo Continue, not UiPath's Break and Continue, in a Reparo Process. UiPath's own act only on
UiPath's loops.

## One action per Task

Put one click, one typed text or one other action on the application in each Reparo Task. Split a Task that
does two:

```
Reparo Task "Log in"                     Reparo Task "Enter the user name"
  Type Into 'User'                          Type Into 'User'
  Type Into 'Password'          becomes   Reparo Task "Enter the password"
  Click 'Log in'                            Type Into 'Password'
                                          Reparo Task "Log in"
                                            Click 'Log in'
```

Checks, such as Check App State, can go in the same Task as the action they belong to. So can UiPath
activities that read from the application, such as Get Text.

Reparo is told one thing about each Event of a Task: its action, or else the last value it read. A Task where
two different actions succeed is a Process bug. It fails as it ends, with this message:

```
Task 'Log in' did two UI actions, 'type_into' and then 'click'. A Task holds one UI action: give each its own Reparo Task.
```

The same action may run again in a Retry Scope, and a Try Catch may do it another way in its Catch, because only
one of the two succeeds:

```
Reparo Task "Confirm the approval"
  Try Catch
    Try:   Click 'Approve'
    Catch: Keyboard Shortcuts 'Alt+A'
```

Studio warns when more than one action in a Task may succeed. In a Try Catch, put the action last in the Try: if
something after it fails, the Catch's action runs as well, and the Task then has two. An action in the Finally always
counts as one more.

A UiPath activity counts as an action, a read or a check when it has a target on the screen. One that a UiPath
package builds from other UiPath activities counts once.

## Other workflow files

Put each Invoke Workflow File in a Reparo Subprocess of its own, with nothing else in it. A Reparo Subprocess is a
Reparo Task whose one action is the invoke. In the UI log, Reparo sees the action `invoke_workflow_file` with the file's
path as its input. It never gets the values the arguments have in the run, but the `xaml` Process model holds what you
wrote in them, as it does for a Task.

**Recoverable** and **Secret** work as a Reparo Task's do, on this run only. They don't reach into a file with its own
Reparo Process: its run still hands over its own failures and sends its own UI log in clear. Set both on the blocks in
that file.

```
Reparo Process "File the expenses"
  Reparo Activity "File the report"
    Reparo Subprocess "Sign in"                 Instrumented: True
      Invoke Workflow File 'Shared\SignIn.xaml'
    Reparo Subprocess "Attach the receipts"
      Invoke Workflow File 'AttachReceipts.xaml'
    Reparo Task "Send the report"
      Click 'Send'
```

**Instrumented** says whether the file has a Reparo Process of its own. When you choose the file by its path, Studio
sets it from that file, and one Undo takes both back. If the file gains or loses its Reparo Process later, Studio marks
the Reparo Subprocess with an Error. Set it yourself when the path is an expression, which Studio can't check.

**Instrumented on: the file has its own Reparo Process.** The file runs as its own run. It has its own Variables, UI log
and Recovery, and it reports its own result to Reparo. It takes the case id of the run that invokes it, unless its own
CaseId gives another. A failure that leaves the file never goes to Reparo a second time, however many files it passes
through: it goes on to your own handlers.

**Instrumented off (the default): the file has no Reparo Process.** A UI failure anywhere in the file is the Reparo
Subprocess's failure. Reparo sees that the invoke failed, not which UiPath activity in the file did. When Reparo names
the Reparo Subprocess, **the whole file runs again from its start**, so everything the file does must be safe to repeat.
If that is too much to repeat, give the file its own Reparo Process.

- **One Recovery per run.** Each run of an instrumented file may have one, also when a loop runs the file in each pass.
  All the files without a Reparo Process share the one Recovery of the run that invokes them.
- **Arguments aren't Variables.** Reparo doesn't get their values and can't change them. When the run goes on at a
  Reparo Subprocess, the invoke reads its In arguments again. A Variable you pass to one has the value it had when the
  Reparo Subprocess started, or the one Reparo returned.
- **A change inside an object stays.** If the file adds a row to a DataTable it got as an argument and then fails, and
  the DataTable isn't a Variable of the Reparo Process, the row is still there when the file runs again.

If Instrumented doesn't match the file, a Warning in the log says so once a failure leaves the file:

```
[Reparo.recovery] The file Subprocess 'Sign in' invokes has a Reparo Process, but the Subprocess isn't Instrumented (case_id=..., ...)
[Reparo.recovery] The file Subprocess 'Sign in' invokes has no Reparo Process around what failed, but the Subprocess is Instrumented (case_id=..., ...)
```

A wrong setting never sends a failure to Reparo twice. With Instrumented on and no Reparo Process in the file, no UI
failure in the file goes to Reparo at all.

### Isolated

An invoke with **Isolated** on runs the file in a Windows process of its own. An instrumented file works the same way
there: it has its own run and Recovery, and takes the case id.

**Leave Isolated off for a file without a Reparo Process.** UiPath rebuilds most exceptions as they leave an Isolated
invoke, and that loses the Bridge's mark that says whether a run in the file already gave the failure to Reparo. The
Bridge then never hands the failure over:

```
[Reparo.recovery] Not handed to Reparo: an Isolated invoke hides whether the run of a file it invoked already had it (case_id=..., ...)
```

On a test machine (Robot 26.10), Modern and Classic UI failures lost the mark this way. UiPath sometimes keeps a
Classic one whole, mark included. The Bridge then knows which runs had it, and hands it over if none did. If the file
must be Isolated, give it its own Reparo Process and turn Instrumented on.

## Names

A block's name is its display name. Say what the block achieves, not how it does it. The name then stays true
when the screen changes.

| Block | Write | Not |
| --- | --- | --- |
| Reparo Process | Approve a spending request | Main |
| Reparo Activity | Open the request | Sequence 2 |
| Reparo Task | Confirm the approval | Click the green button |
| Reparo Subprocess | Sign in | Invoke SignIn.xaml |

## Case id

Reparo tells one run's failures from another's by the run's case id. By default it's the job's Key, the id Orchestrator
shows for the job. Every run has one, a run from Studio too.

To use your own, such as an invoice number, set Reparo Process's **CaseId** to a String expression, such as
`in_InvoiceId`. The Bridge evaluates it once, when the run starts. A blank result, or `Nothing`, gives the default.
If the expression throws, the run stops there: no block runs, and the exception leaves Reparo Process for your own
handlers.

When a run invokes a file that has its own Reparo Process, that file's run takes the invoking run's case id as its
default, at any depth and in an Isolated invoke too. Reparo then knows that both runs belong to the same case.

## Recovery task

Reparo Activity's **RecoveryTask** tells Reparo what the Activity must achieve, in words, such as "Approve the request
on the open spending form". It is a String expression, evaluated each time the Activity starts. Blank: the Activity's
name. It is experimental: Reparo doesn't use it yet, and it may change.

## Variables

Declare a Variable on Reparo Process when Reparo may need it to repair the screen. In Studio, open Data Manager >
Variables and set its scope to the Reparo Process. Studio shows that scope under the workflow file's name, such as
Main, when Reparo Process is the outermost block. When it is inside a UiPath activity and the list doesn't offer it,
turn off the button beside **Scope**, which limits the list to what you selected on the canvas.

Reparo gets the Variables declared there with a failure, by name and in plain text. It never gets the values that
arguments, or UiPath variables declared anywhere else, have in the run.

When Reparo has repaired the screen, the run goes on with the Variables **as they were when the failed Task
started**, and not with what that Task had changed. **The Variables Reparo returns replace those start values.** If
Reparo approved two of three requests itself, it returns the count those two leave, and your Process goes on from
there. Each Reparo For Each's Item is then set again, to the item of the pass the run goes on in.

Some Variables can't leave the run. Reparo doesn't get the values they have there, and the Task starts again with
the same object:

| Reparo sees it and may change it | Stays in the run |
| --- | --- |
| Text, numbers, Boolean, dates and times | SecureString, and anything that holds one |
| Arrays, lists and dictionaries of these | Variables of type Object |
| JObject | Exception, Image, MailMessage, UiElement |
| Classes made of public properties of these | Classes that keep private data |
| DataTable | DataRow, and a list or dictionary of DataTables |

- A Dictionary(Of String, Object) is sent while every value in it is text, Boolean, Double or Int64. Other values,
  such as an Int32, would come back as another type, so it then stays in the run.
- If the Task changes an object that stays in the run, for example by adding to a collection, and then fails, the
  change stays.
- A Decimal that Reparo changes comes back with about 15 digits.
- When a run starts, one Warning in the log names the Variables that stay in it, with their types.

**Don't declare a password on Reparo Process.** A String Variable there is sent as it is. Fetch the password in the
Task that types it instead: see [Secrets](secrets.md).

If Reparo returns a value that doesn't fit the Variable's type, the run ends with the original exception, as when
Reparo can't repair the screen.

## What Reparo reads of your workflow file

With a failure, Reparo gets a **Process model**: a description of the whole Process, so it knows what comes before
and after the Task that failed. By default, that is the workflow file that runs. The Bridge leaves out only what
Studio's designer uses, such as sizes and the lists of imported namespaces. Everything else goes **in plain text**:
names, annotations, selectors, expressions, the Variables' defaults, and any text you typed into a property. Only
the values inside a [Secret Task](secrets.md#secret-tasks), and the defaults of Variables that stay in the run, go
as `***`. Never write a password or another secret in the workflow file.

The Reparo tab's Process model format, or `REPARO_MODEL_FORMAT` on the Robot machine, sets what Reparo gets
instead (see [Settings](install-and-settings.md)):

| Value | What Reparo gets |
| --- | --- |
| `xaml` (default) | The workflow file |
| `bpmn` | Only the Tasks, with their names, and the branches and loops between them, in BPMN. A Reparo Subprocess names the file it invokes, when its path is plain text and not an expression |
| `compact` | The same as `bpmn`, as a short outline |

Neither `bpmn` nor `compact` holds a condition's or a list's expression: Reparo sees a Reparo If's, Reparo Switch's
and Reparo While's name and its arms or body, each case's value, where each Reparo Break and Reparo Continue goes, and
the names written in a Reparo For Each's Over and Item.

The value is in lowercase. Any other value is a [bad setting](install-and-settings.md#a-bad-setting): no failure
goes to Reparo.

Reparo gets `bpmn` when the Bridge can't use the workflow file, and the log says why:

```
[Reparo.recovery] The Process model is bpmn, not xaml: C:\...\Main.xaml can't be read (FileNotFoundException) (case_id=..., ...)
```

It also does when a Reparo Task has no `WorkflowViewState.IdRef` in the file, which happens only in a file written
outside Studio. Open and save that file in Studio to give it one.

## When an action fails

When UiPath can't find or use something on the screen, Reparo Task hands the failure to Reparo. Your application
stays open. Once Reparo has repaired the screen, it names the Task and loop passes the run goes on at:

- **The failed Task**, which then runs again.
- **A later Task**, when Reparo did the failed Task's work itself. The Tasks in between don't run.
- **An earlier Task**, when the screen has to be reached again. The Tasks from there on run again.

The Task may be in another Reparo Activity, or in another pass of a loop, such as the next request. The blocks
between the failure and that Task complete without running anything more. UiPath scopes on the way, such as a card,
complete as they normally do.

**Reparo's choice wins over a condition.** Reparo may name a Task in the arm of a Reparo If that its Condition
doesn't pick now, in a case of a Reparo Switch that its Expression doesn't pick, or in a pass of a Reparo While that
its Condition wouldn't start. The run goes on there, and the log has a Warning:

```
[Reparo.run] Reparo's Continuation takes the Then arm of 'Over budget?', which its condition doesn't pick (case_id=...)
[Reparo.run] Reparo's Continuation takes pass 3 of 'Requests left?', which its condition doesn't pick (case_id=...)
```

A Reparo While has no list, so Reparo may name a pass from 0 up to one past the last pass the run started in it,
under the same passes of the loops around it: one past lets Reparo end the pass that failed and start the next. In a
Reparo While the run never entered, only pass 0.

If Reparo names a Task this Process doesn't have, the wrong number of passes, a pass past the end of a Reparo For
Each's list, or a Reparo While pass out of that range, the run ends with the original exception, as when Reparo
can't repair the screen.

**A Task may run more than once**, so its side effects must be safe to repeat. Say a Task adds a row to a
spreadsheet and then clicks Save. If the click fails, the row is added again, unless the Task first checks whether
it is there.

**A jump back can rerun the card.** When Reparo names a Task in an earlier Activity of the same Use
Application/Browser card, the card may start again, and what Reparo fixed on the screen may be lost.
[Applications](applications.md#where-the-run-goes-on) says when, and how to avoid it.

Reparo gets one failure per run. After that, or if Reparo can't repair the screen, the exception leaves Reparo
Process unchanged. The same happens when Reparo can't be reached, refuses the failure or gives no sign of life for
2 minutes, and for any other exception that nothing inside the Task catches. Your own Try Catch around Reparo Process
gets the same exception as before. If Reparo tried and failed, UiPath's error trace starts at the Reparo Task, not at
the activity inside it.

With a Global Exception Handler, UiPath also calls it for Reparo Process, and for a Reparo Activity in a card, once
the exception leaves them. Return Continue there: Retry would run the whole block again.
