# Building a process

You mark up a workflow file with Reparo's blocks. The UiPath activities inside them run as they did before.

| Block | What it holds |
| --- | --- |
| Reparo Process | The whole process |
| Reparo Activity | The Events that together reach one part of the goal |
| Reparo Event | One action on an application, with the checks around it |
| Reparo If | Two arms, Then and Else; the run takes one of them |
| Reparo For Each | Blocks that run once for each item of a list |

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
- Reparo If and Reparo For Each go between Activities, or between Events inside an Activity. They may hold each
  other, at any depth, but never go inside a Reparo Event.
- A UiPath scope, such as a Use Application/Browser card, goes around Reparo Activities. Don't put one inside
  a Reparo Activity or a Reparo Event.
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

Use Reparo If and Reparo For Each, not UiPath's If and For Each, to branch or loop between Events. Reparo sees them,
so it can continue the run at any Event in any pass of a loop.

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

**Don't declare a password on Reparo Process.** A String Variable there is sent as it is. A SecureString stays in the
run, but Studio's Workflow Analyzer reports an Error (ST-SEC-008) when an Event uses it. Fetch the password in the Event
that types it, into a SecureString declared on a Sequence inside that Event:

```
Reparo Event "Enter the password"
  Sequence                          declares password, a SecureString
    Get Credential                  fills password
    Type Into 'Password'            types password
```

If Reparo returns a value that doesn't fit the Variable's type, the run ends with the original exception, as when
Reparo can't repair the screen.

## What Reparo reads of your workflow file

With a failure, Reparo gets a **Process model**: a description of the whole Process, so it knows what comes before
and after the Event that failed. By default, that is the workflow file that runs. The Bridge leaves out only what
Studio's designer uses, such as sizes and the lists of imported namespaces. Everything else goes **in plain text**:
names, annotations, selectors, expressions, the Variables' defaults, and any text you typed into a property. Never
write a password or another secret in the workflow file.

The Reparo tab's Process model format, or `REPARO_MODEL_FORMAT` on the Robot machine, sets what Reparo gets
instead (see [Settings](install-and-settings.md)):

| Value | What Reparo gets |
| --- | --- |
| `xaml` (default) | The workflow file |
| `bpmn` | Only the Events, with their names, and the branches and loops between them, in BPMN |
| `compact` | The same as `bpmn`, as a short outline |

Neither `bpmn` nor `compact` holds a condition's or a list's expression: Reparo sees a Reparo If's name and its arms,
and the names written in a Reparo For Each's Over and Item.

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
doesn't pick now. The run goes on there, and the log has a Warning:

```
[Reparo.run] Reparo's Continuation takes the Then arm of 'Over budget?', which its condition doesn't pick (case_id=...)
```

If Reparo names an Event this Process doesn't have, the wrong number of passes, or a pass past the end of the
list, the run ends with the original exception, as when Reparo can't repair the screen.

**An Event may run more than once**, so its side effects must be safe to repeat. Say an Event adds a row to a
spreadsheet and then clicks Save. If the click fails, the row is added again, unless the Event first checks whether
it is there.

**A jump back reruns the card.** When Reparo names an earlier Activity inside the same Use Application/Browser card,
the card runs again from its start, and if it opened the application, it closes and opens it again. What Reparo
fixed on the screen is then lost. A card that only attaches to an application opened earlier avoids this.

Reparo gets one failure per run. After that, or if Reparo can't repair the screen, the exception leaves Reparo
Process unchanged. The same happens when Reparo can't be reached, refuses the failure or is silent for 2 minutes,
and for any other exception that nothing inside the Event catches. Your own Try Catch around Reparo Process gets
the same exception as before. If Reparo tried and failed, UiPath's error trace starts at the Reparo Event, not at
the activity inside it.

With a Global Exception Handler, UiPath also calls it for Reparo Process, and for a Reparo Activity in a card, once
the exception leaves them. Return Continue there: Retry would run the whole block again.
