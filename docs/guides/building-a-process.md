# Building a process

You mark up a workflow file with Reparo's blocks. The UiPath activities inside them run as they did before.

| Block | What it holds |
| --- | --- |
| Reparo Process | The whole process |
| Reparo Activity | The Events that together reach one part of the goal |
| Reparo Event | One action on an application, with the checks around it |
| Reparo If | Two arms, Then and Else; the run takes one of them |
| Reparo Switch | One arm per case, and a Default; the run takes one of them |
| Reparo For Each | Blocks that run once for each item of a list |
| Reparo While | Blocks that run again while a condition holds |
| Reparo Break | Nothing; it leaves the loop around it |
| Reparo Continue | Nothing; it starts the next pass of the loop around it |

```
Reparo Process "Approve a spending request"
  Reparo Activity "Open the request"
    Reparo Event "Show the pending requests"
      Click 'Pending'
    Reparo Event "Open the first request"
      Check App State 'List loaded'
      Click 'First row'
  Reparo Activity "Approve the request"
    Reparo Event "Write the reason"
      Type Into 'Reason'
    Reparo Event "Confirm the approval"
      Click 'Approve'
```

Activities run in order, and so do the Events inside each one. To branch or loop, see
[Branches and loops](#branches-and-loops).

## Nesting

- A Reparo Event goes in a Reparo Activity, and a Reparo Activity in a Reparo Process. No Reparo Process goes
  inside another, and no Reparo Activity either.
- Reparo If, Reparo Switch, Reparo For Each, Reparo While, Reparo Break and Reparo Continue go between Activities,
  or between Events inside an Activity. They may hold each other, at any depth, but never go inside a Reparo Event.
- A UiPath scope, such as a Use Application/Browser card, goes around Reparo Activities. Don't put one inside
  a Reparo Activity or a Reparo Event. See [Applications](applications.md).
- A Reparo Event holds only UiPath activities that have no body of their own. A Sequence may group them, and
  a Try Catch or Retry Scope may wrap them.

```
Reparo Process "Approve a spending request"
  Use Application/Browser 'Spending'
    Reparo Activity "Open the request"
      Reparo Event "Open the first request"
        Retry Scope
          Click 'First row'
```

## Branches and loops

Use Reparo If, Reparo Switch, Reparo For Each and Reparo While, not UiPath's If, Switch, For Each, While and Do
While, to branch or loop between Events. Reparo sees them, so it can continue the run at any Event in any pass of a
loop.

```
Reparo Process "Approve the spending requests"
  Reparo Activity "Open the requests"
    Reparo Event "Show the pending requests"
  Reparo For Each "Each request"                Over: requests  Item: request
    Reparo Activity "Review the request"
      Reparo Event "Open the request"
      Reparo For Each "Each line"               Over: lines  Item: line
        Reparo Event "Check the line"
      Reparo If "Over budget?"                  Condition: total > budget
        Then:
          Reparo Event "Escalate the request"
        Else:
          Reparo Event "Approve the request"
```

**Reparo If** runs its Then arm when its Condition is True, and its Else arm when it is False. Either arm may be
empty.

**Reparo For Each** runs its Body once for each item of a list, in order:

- **Over** names the list and **Item** the variable that holds each item. Both are Variables declared on Reparo
  Process (see [Variables](#variables)): write just the Variable's name in each, such as `requests` and `request`.
  Anything else is a Process bug, and so is an Over whose value is neither a list nor an array.
- Each pass reads the list again. If an Event adds an item to it, the loop also runs for that item.
- The first pass is pass 0. In the log and in what Reparo gets, an Event inside loops has one `#` and a pass for
  each loop around it, outermost first: "Check the line #1#0" is the first line of the second request.

**Reparo Switch** runs the case whose value equals its Expression, and its Default when no case does. Like UiPath's
Switch, it has a type for its values, such as String or Int32. Any case, and the Default, may be empty.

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
      Reparo Event "Open the next request"
      Reparo If "Already approved?"             Condition: status = "Approved"
        Then:
          Reparo Continue
      Reparo Switch "Request type?"             Expression: type
        Case "Purchase":
          Reparo Event "Approve the purchase"
        Default:
          Reparo Event "Send to review"
      Reparo If "Out of budget?"                Condition: budget <= 0
        Then:
          Reparo Break
    Reparo Event "Close the queue"
```

**Reparo Break** leaves the innermost Reparo For Each or Reparo While around it, and the run goes on after that loop.
**Reparo Continue** ends the pass it is in, and the loop goes on as at the end of a pass: a Reparo For Each takes the
next item, and a Reparo While checks its Condition. Both act only on Reparo loops: a Reparo If or Reparo Switch
between them and their loop doesn't stop them. The blocks in between complete without running anything more, and
UiPath scopes on the way, such as a card, close as they normally do. Neither is an Event, so Reparo doesn't see them in
the UI log.

Use Reparo Break and Reparo Continue, not UiPath's Break and Continue, in a Reparo Process. UiPath's own act only on
UiPath's loops.

## One action per Event

Put one click, one typed text or one other action on the application in each Reparo Event. Split an Event that
does two:

```
Reparo Event "Log in"                     Reparo Event "Enter the user name"
  Type Into 'User'                          Type Into 'User'
  Type Into 'Password'          becomes   Reparo Event "Enter the password"
  Click 'Log in'                            Type Into 'Password'
                                          Reparo Event "Log in"
                                            Click 'Log in'
```

Checks, such as Check App State, can go in the same Event as the action they belong to. So can UiPath
activities that read from the application, such as Get Text.

Reparo is told one thing about each Event that ran: its action, or else the last value it read. An Event where
two different actions succeed is a Process bug. It fails as it ends, with this message:

```
Event 'Log in' did two UI actions, 'type_into' and then 'click'. An Event holds one UI action: give each its own Reparo Event.
```

The same action may run again in a Retry Scope, and a Try Catch may do it another way in its Catch, because only
one of the two succeeds:

```
Reparo Event "Confirm the approval"
  Try Catch
    Try:   Click 'Approve'
    Catch: Keyboard Shortcuts 'Alt+A'
```

A UiPath activity counts as an action, a read or a check when it has a target on the screen. One that a UiPath
package builds from other UiPath activities counts once.

## Names

A block's name is its display name. Say what the block achieves, not how it does it. The name then stays true
when the screen changes.

| Block | Write | Not |
| --- | --- | --- |
| Reparo Process | Approve a spending request | Main |
| Reparo Activity | Open the request | Sequence 2 |
| Reparo Event | Confirm the approval | Click the green button |

## Case id

Reparo tells one run's failures from another's by the run's case id. By default it's the job's Key, the id Orchestrator
shows for the job. Every run has one, a run from Studio too.

To use your own, such as an invoice number, set Reparo Process's **CaseId** to a String expression, such as
`in_InvoiceId`. The Bridge evaluates it once, when the run starts. A blank result, or `Nothing`, gives the job's Key.
If the expression throws, the run stops there: no block runs, and the exception leaves Reparo Process for your own
handlers.

## Recovery task

Reparo Activity's **RecoveryTask** tells Reparo what the Activity must achieve, in words, such as "Approve the request
on the open spending form". It is a String expression, evaluated each time the Activity starts. Blank: the Activity's
name. It is experimental: today only [eval mode](install-and-settings.md#eval-mode) reads it, and it may change.

## Variables

Declare a Variable on Reparo Process when Reparo may need it to repair the screen. In Studio, open Data Manager >
Variables and set its scope to the Reparo Process. Studio shows that scope under the workflow file's name, such as
Main, when Reparo Process is the outermost activity. Reparo gets the Variables declared there with a failure, by name
and in plain text. It never gets the values that arguments, or UiPath variables declared anywhere else, have in the
run.

When Reparo has repaired the screen, the run goes on with the Variables **as they were when the failed Event
started**, and not with what that Event had changed. **The Variables Reparo returns replace those start values.** If
Reparo approved two of three requests itself, it returns the count those two leave, and your Process goes on from
there. Each Reparo For Each's Item is then set again, to the item of the pass the run goes on in.

Some Variables can't leave the run. Reparo doesn't get the values they have there, and the Event starts again with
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
- If the Event changes an object that stays in the run, for example by adding to a collection, and then fails, the
  change stays.
- A Decimal that Reparo changes comes back with about 15 digits.
- When a run starts, one Warning in the log names the Variables that stay in it, with their types.

**Don't declare a password on Reparo Process.** A String Variable there is sent as it is. Fetch the password in the
Event that types it instead: see [Secrets](secrets.md).

If Reparo returns a value that doesn't fit the Variable's type, the run ends with the original exception, as when
Reparo can't repair the screen.

## What Reparo reads of your workflow file

With a failure, Reparo gets a **Process model**: a description of the whole Process, so it knows what comes before
and after the Event that failed. By default, that is the workflow file that runs. The Bridge leaves out only what
Studio's designer uses, such as sizes and the lists of imported namespaces. Everything else goes **in plain text**:
names, annotations, selectors, expressions, the Variables' defaults, and any text you typed into a property. Only
the values inside a [Secret Event](secrets.md#secret-events), and the defaults of Variables that stay in the run, go
as `***`. Never write a password or another secret in the workflow file.

The Reparo tab's Process model format, or `REPARO_MODEL_FORMAT` on the Robot machine, sets what Reparo gets
instead (see [Settings](install-and-settings.md)):

| Value | What Reparo gets |
| --- | --- |
| `xaml` (default) | The workflow file |
| `bpmn` | Only the Events, with their names, and the branches and loops between them, in BPMN |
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

It also does when a Reparo Event has no `WorkflowViewState.IdRef` in the file, which happens only in a file written
outside Studio. Open and save that file in Studio to give it one.

## When an action fails

When UiPath can't find or use something on the screen, Reparo Event hands the failure to Reparo. Your application
stays open. Once Reparo has repaired the screen, it names the Event and loop passes the run goes on at:

- **The failed Event**, which then runs again.
- **A later Event**, when Reparo did the failed Event's work itself. The Events in between don't run.
- **An earlier Event**, when the screen has to be reached again. The Events from there on run again.

The Event may be in another Reparo Activity, or in another pass of a loop, such as the next request. The blocks
between the failure and that Event complete without running anything more. UiPath scopes on the way, such as a card,
complete as they normally do.

**Reparo's choice wins over a condition.** Reparo may name an Event in the arm of a Reparo If that its Condition
doesn't pick now, in a case of a Reparo Switch that its Expression doesn't pick, or in a pass of a Reparo While that
its Condition wouldn't start. The run goes on there, and the log has a Warning:

```
[Reparo.run] Reparo's Continuation takes the Then arm of 'Over budget?', which its condition doesn't pick (case_id=...)
[Reparo.run] Reparo's Continuation takes pass 3 of 'Requests left?', which its condition doesn't pick (case_id=...)
```

A Reparo While has no list, so Reparo may name a pass from 0 up to one past the last pass the run started in it,
under the same passes of the loops around it: one past lets Reparo end the pass that failed and start the next. In a
Reparo While the run never entered, only pass 0.

If Reparo names an Event this Process doesn't have, the wrong number of passes, a pass past the end of a Reparo For
Each's list, or a Reparo While pass out of that range, the run ends with the original exception, as when Reparo
can't repair the screen.

**An Event may run more than once**, so its side effects must be safe to repeat. Say an Event adds a row to a
spreadsheet and then clicks Save. If the click fails, the row is added again, unless the Event first checks whether
it is there.

**A jump back can rerun the card.** When Reparo names an Event in an earlier Activity of the same Use
Application/Browser card, the card may start again, and what Reparo fixed on the screen may be lost.
[Applications](applications.md#where-the-run-goes-on) says when, and how to avoid it.

Reparo gets one failure per run. After that, or if Reparo can't repair the screen, the exception leaves Reparo
Process unchanged. The same happens when Reparo can't be reached, refuses the failure or is silent for 2 minutes,
and for any other exception that nothing inside the Event catches. Your own Try Catch around Reparo Process gets
the same exception as before. If Reparo tried and failed, UiPath's error trace starts at the Reparo Event, not at
the activity inside it.

With a Global Exception Handler, UiPath also calls it for Reparo Process, and for a Reparo Activity in a card, once
the exception leaves them. Return Continue there: Retry would run the whole block again.
