# Failures

Reparo gets a failure only when it is a UI failure that nothing inside its Reparo Task resolved. Process bugs,
Infrastructure failures and business exceptions go to your own handlers, as they did without the Bridge.

## What acts first

When an activity in a Reparo Task fails, these act in order, innermost first:

1. Healing Agent, Verify execution, ContinueOnError and Retry Scope inside the Task.
2. Your Try Catch inside the Task, and the Global Exception Handler at your own levels inside it.
3. Reparo, while the failed screen is still open, before any Use Application/Browser card around the Task closes
   its app.
4. Everything outside the Task: your Try Catch blocks, the Global Exception Handler, REFramework.

If Reparo can't help, the Reparo Task rethrows the original exception, the same object, and everything in step 4
gets it as it would without the Bridge, but for one thing: UiPath sets the exception's `Source` to the name of the
Reparo Task that rethrew it, not of the UiPath activity that failed.

Reparo gets at most one failure per run. A UI failure after Reparo's Continuation goes straight to your handlers.
A retried Transaction is a new run. So is a file with its own Reparo Process, each time a Reparo Subprocess
invokes it: see [Other workflow files](building-a-process.md#other-workflow-files).

## Which failures are UI failures

UiPath's UI activities throw `UiPath.Core.CoreAPIException` (Classic) or a type in
`UiPath.UIAutomationNext.Exceptions` (Modern). The Bridge looks at the exception and at the ones inside it,
outermost first, and the first type in this table decides. A type that derives from one in the table counts as
that one. The two "any other" rows decide only when no other type has a row, so a UI exception that wraps a
network failure is an Infrastructure failure. Any other exception is a Process bug.

The **Seen** column marks the types a Robot threw on a test machine (Robot 26.10, UiPath.UIAutomation.Activities
25.10.43, UiPath.System.Activities 25.10.5). The other rows come from the packages' exception types, read by name.

| What failed | Exception thrown | Kind | `error_code` | Seen |
| --- | --- | --- | --- | --- |
| Modern Click or Get Text: the element isn't there, or the app was closed | `UiPath.UIAutomationNext.Exceptions.NodeNotFoundException` | UI failure | `UiElementTimeout` | Yes |
| Modern: the target app or window isn't found, or isn't the expected one | `ApplicationNotFoundException`, `WrongTargetApplicationException`, `RuntimeTimeoutException`, `RuntimeFindException` (Modern) | UI failure | `UiElementTimeout` | |
| Modern: more than one element matches the target | `NodeAmbiguousException` (Modern) | UI failure | `UiElementAmbiguous` | |
| Modern Click with Verify execution, and the check fails | `UiPath.UIAutomationNext.Exceptions.VerifyActivityExecutionException` | UI failure | `ExpectationNotMet` | Yes |
| Modern Select Item on a control that isn't a list | `UiPath.UIAutomationNext.Exceptions.UiAutomationException`, wrapping a `COMException` | UI failure | `UiActionFailed` | Yes |
| Any other Modern UI failure, such as a popup in the way | A type deriving from `UiAutomationException` | UI failure | `UiActionFailed` | |
| Classic Click: the window or element isn't there, or the app was closed | `UiPath.Core.SelectorNotFoundException` | UI failure | `UiElementTimeout` | Yes |
| Classic: the element or the window can't be found | `UiPath.Core.FindElementException`, `UiPath.Core.InvalidWindowException` | UI failure | `UiElementTimeout` | |
| Any other Classic UI failure | A type deriving from `UiPath.Core.CoreAPIException` | UI failure | `UiActionFailed` | |
| Modern selector that isn't valid, for example built by an expression | `UiPath.UIAutomationNext.Exceptions.InvalidSelectorException` | Process bug | | Yes |
| Classic selector that isn't valid | `UiPath.Core.InvalidSelectorException`, wrapping an `XmlException` | Process bug | | Yes |
| A setting the activity can't use: attach mode, browser type, input mode, a property, a web-only activity, a URL, an input element | `InvalidFilterSelectorException` (Classic); `InvalidTargetAttachModeException`, `InvalidRuntimeBrowserTypeException`, `InputModeNotSupportedException`, `PropertyNotSupportedException`, `RestrictedToWebException`, `BrowserInvalidURLException`, `InvalidInUiElementException` (Modern) | Process bug | | |
| Classic Open Browser, and the browser has no UiPath extension | `UiPath.Core.BrowserOperationException`, wrapping a `COMException` | Infrastructure failure | | Yes |
| Modern: a missing or old web driver, no browser, no connection to UiPath's automation process | `CannotFindWebDriverExecutableException`, `BrowserRequiresNewerWebDriverExecutableException`, `WebDriverZipIncorrectException`, `BrowserNotFoundException`, `NotConnectedException`, `UIAutomationExeAssistantException`, `UIAutomationExeLockedException`, `UIAutomationExeNotRunningException` (Modern) | Infrastructure failure | | |
| Orchestrator or an HTTP service can't be reached or refuses | `OrchestratorNotConnectedException`, `OrchestratorNotFoundException`, `OrchestratorUnauthorizedException`, `OrchestratorNoPersonalWorkspaceException`, `HttpServiceException` (Modern); `UiPath.Core.Activities.OrchestratorHttpException`; `UiPath.Semantic.Activities.Exceptions.HttpRequestTimeoutException` | Infrastructure failure | | |
| Read Text File on a path that doesn't exist | `AggregateException`, wrapping `System.IO.DirectoryNotFoundException` | Infrastructure failure | | Yes |
| A file, network or HTTP activity fails | `System.IO.IOException`, `UiPath.Core.Activities.FileSystemException`, `System.Net.Http.HttpRequestException`, `System.Net.WebException`, `System.Net.Sockets.SocketException` | Infrastructure failure | | |
| A value of the wrong type | `InvalidCastException`, wrapping a `FormatException` | Process bug | | Yes |
| Throw of a business exception | `UiPath.Core.BusinessRuleException` | Business exception | | Yes |

An Isolated Invoke Workflow File throws a `ChildWorkflowException` in place of some of its file's exceptions, such as
the Modern ones and most Classic ones. The Bridge reads the original type's name from it and looks that name up in the
table, without the types it derives from. A UI failure that arrives this way
[never goes to Reparo](building-a-process.md#isolated).

A Modern Click whose target matches several elements doesn't fail: it clicks the first one.

`error_description` says what failed, in a sentence for the type UiPath threw, and ends with that type's name.
It never holds UiPath's message, a selector or a stack trace, because those can hold what the Event typed or read.
The name comes from the exception that decided, so a `SelectorNotFoundException` says so, although its row is
`FindElementException`'s.

| Exception thrown | `error_code` | `error_description` |
| --- | --- | --- |
| `NodeNotFoundException` (Modern), `FindElementException` (Classic) | `UiElementTimeout` | The UI element this Event acts on was not found (NodeNotFoundException). |
| `RuntimeFindException` (Modern) | `UiElementTimeout` | The UI element this Event acts on could not be found (RuntimeFindException). |
| `RuntimeTimeoutException` (Modern) | `UiElementTimeout` | The UI action in this Event timed out (RuntimeTimeoutException). |
| `ApplicationNotFoundException` (Modern) | `UiElementTimeout` | The application this Event acts on was not found (ApplicationNotFoundException). |
| `WrongTargetApplicationException` (Modern) | `UiElementTimeout` | The window this Event found belongs to another application than the one it expects (WrongTargetApplicationException). |
| `InvalidWindowException` (Classic) | `UiElementTimeout` | The window this Event acts on was not found or is no longer open (InvalidWindowException). |
| `NodeAmbiguousException` (Modern) | `UiElementAmbiguous` | More than one UI element matches the one this Event acts on (NodeAmbiguousException). |
| `VerifyActivityExecutionException` (Modern) | `ExpectationNotMet` | The check after this Event's UI action found the UI in another state than it expects (VerifyActivityExecutionException). |
| Any other Modern or Classic UI exception | `UiActionFailed` | A UI action in this Event failed (PopupDetectedException). |

A failure outside every Reparo Task, such as in a condition or a loop's list, never reaches Reparo.

## Keeping a failure from Reparo: Recoverable

Reparo Activity, Reparo Task and Reparo Subprocess have a **Recoverable** property, a Boolean expression that is True
by default. Set it to False, or to an expression, to send that block's UI failures straight to your handlers. The
expression is read each time the block starts. It doesn't reach into a file with its own Reparo Process.

A Task can't opt back in: if its Activity is not recoverable, neither are its Tasks.

When the Bridge doesn't hand a failure over, it writes why to the Execution log at Information, for example
`[Reparo.recovery] Not handed to Reparo: Activity 'Approve the request' is not recoverable`.

## The Global Exception Handler

The Global Exception Handler runs at each level that a UiPath parent schedules, before that parent's Try Catch.
With the Bridge's blocks:

- **Return Continue** to hand a failure on to Reparo. Ignore, Abort and a Retry that succeeds keep it from Reparo.
- **Retry only at the activity that failed.** A Retry at a Sequence above it runs the whole Sequence again,
  actions that already succeeded included.
- **It runs again after a failed Recovery**, at your levels above the Task, because the Reparo Task rethrows the
  original exception.

Known limitations:

- **It never runs at a level a Bridge block schedules:** the activity directly in a Reparo Task's Body, the Task
  itself, a Reparo Activity directly in a Reparo Process, and a card directly in a Reparo Process. Put the
  activities in a Task's Body inside a Sequence if your handler must see them.
- **A Reparo Activity inside a card gets one call**, because the card's Sequence is a UiPath level.

For example, the same thrown failure calls the handler at these levels:

| Workflow | Levels where the Global Exception Handler runs |
| --- | --- |
| Sequences only: Process > Activity > Task > Sequence > Throw | Throw, Sequence, Task, Activity, Process |
| The Bridge's blocks | Throw, Process |
| Sequences only, inside a card | Throw, Sequence, Task, Activity, card, Process |
| The Bridge's blocks, inside a card | Throw, Activity, Process |

## Writing Tasks Reparo can recover

- **Check with a UiPath activity that throws**, such as Verify execution on the Task's action, also when the
  application ends in the wrong state. Your own Throw is a Process bug, and Reparo never sees it.
- **Turn on Healing Agent.** It repairs a target before the failure reaches Reparo.
- **ContinueOnError hides failures.** An activity with ContinueOnError True never fails, so Reparo never sees it,
  and the Task goes on as if it had succeeded. The UI log Reparo gets shows a Modern activity only when it found
  its element, and never shows a Classic one, as the Bridge can't tell whether it failed. Studio warns about a Classic
  one ([RP-VAL-020](messages.md#rp-val-020)). A Classic action still counts as the Task's one action, whether it failed
  or not, so a second action in that Task is a Process bug. A Modern action that failed doesn't count.
- **Give the Bridge an element it can read.** The UI log tells Reparo what each element showed before and after its
  action. When the Bridge can't read that, the run isn't affected, but Reparo gets `[Previous state unavailable]` or
  `[Current state unavailable]` and has less to repair with:

  | The element | What is missing |
  | --- | --- |
  | Its selector is an expression | What it showed before the action |
  | A Modern target that UiPath finds by fuzzy or image search | Often what it showed before the action |
  | A Classic selector inside a window or browser scope, such as Attach Window | Both |
  | It doesn't tell its accessibility state (`aastate`), so it might be a password field | Both |
- **Keep a Try Catch inside the Task, around one action.** A Try Catch around several Activities gets a UI failure
  only after Reparo has tried. If its Catch is the recovery you want, set `Recoverable` to False on the Activities
  inside it.
- **A Finally inside a Task runs while Reparo looks at the screen,** so it must not change what the screen
  shows. Studio warns when it holds an activity that uses the screen ([RP-VAL-021](messages.md#rp-val-021)).

If Reparo never got a failure you expected it to get, see
[Reparo never saw my failure](messages.md#reparo-never-saw-my-failure).
