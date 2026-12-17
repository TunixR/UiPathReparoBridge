# Secrets

When an Event fails, Reparo gets what the run did so far and the workflow file. This page says how to keep a
password, a PIN or a customer's data out of that, and [what still leaves the machine](#what-leaves-the-machine).

## Fetch a secret in the Event that types it

Keep the secret in a Credential asset. Read it with Get Credential and type it as secure text, both in the same
Reparo Event:

```
Reparo Activity "Sign in"
  Reparo Event "Enter the PIN"
    Sequence                          declares pin, a SecureString
      Get Credential                  Password: pin
      Type Into 'PIN'                 SecureText: pin
  Reparo Event "Send the PIN"
    Click 'Sign in'
```

[`examples/sign_in`](../../examples/sign_in/Main.xaml) is this workflow. The Bridge's tests run it on a UiPath
Robot and check that Reparo never gets the PIN.

- **Declare the SecureString on the Sequence that directly holds both UiPath activities.** Anywhere further out,
  Studio's Workflow Analyzer reports an Error (ST-SEC-008). With a Try Catch inside the Event, declare it on the
  Sequence inside the Try, and fetch the secret there.
- **Split a login into Events, and fetch in each.** An Event that types the user name and one that types the
  password each have their own Get Credential.
- **A repair fetches it again.** When the run goes on at this Event, the Event starts from the beginning, so nothing
  has to keep the secret between Events.
- **Never write a secret in the workflow file,** not in a property, not as a default, and not in an annotation or a
  name.

## Secret Events

A Reparo Event is **secret** when its body types secure text: a Type Into with `SecureText` or `IsPassword`, a Type
Secure Text, or a UiPath activity with a `SecurePassword`, such as SAP Login. You don't have to ask, and you can't
turn it off. One such UiPath activity is enough, even in a branch that doesn't run.

Turn on **Secret** on a Reparo Event yourself when it types or reads anything else Reparo mustn't have, such as an
account number. It is a plain True or False, not an expression. A password typed through a Type Into's plain `Text`
needs it too.

| Of a Secret Event, Reparo gets | Reparo doesn't get |
| --- | --- |
| Its name, its action and when it ran | What it typed, or which attribute it read: `***` |
| Which element it acted on, by name or selector | What the element showed before and after: `***` |
| The window's title | |
| In the `xaml` Process model, the body's UiPath activities, with their names, ids, annotations and targets | Every other value in the body, text or expression: `***` |
| Which kind of failure it had | |

Two things aren't masked:

- **The target.** Reparo gets the name, the text or the selector that finds the element, so don't write a secret in
  any of them. A selector that you build with an expression is sent as the expression, such as
  `"<webctrl aaname='" + account + "' />"`, and never with the value it had in the run.
- **The screenshot.** See [A private screen](#a-private-screen).

## Variables

Reparo gets the Variables declared on Reparo Process [in plain text](building-a-process.md#variables), also when
only a Secret Event uses them. Declare what Reparo shouldn't have on a Sequence inside the Event.

A SecureString Variable on Reparo Process is never sent, and neither is one whose type holds a SecureString, such as
NetworkCredential. In the workflow file that Reparo gets, its name shows but its default is `***`. Still, don't declare
one there: it keeps the secret in memory for the whole run. ST-SEC-008 reports a SecureString there as an Error. It
doesn't report a NetworkCredential, but the same goes for it.

## A private screen

During a Recovery, Reparo sees the whole monitor, and nothing on it is masked: not a Secret Event's element, and no
other window. A password box shows dots there too, but an account number shows as it is.

To keep Reparo from a screen it mustn't see, set
[Recoverable](failures.md#keeping-a-failure-from-reparo-recoverable) to False on the Activities and Events that run
while it shows. Their failures then go straight to your handlers.

## UiPath's own logs

The Bridge's log lines start with `[Reparo.`. They never hold typed text, a Variable's value or the Robot key. UiPath
writes its own lines, and a Secret Event doesn't change those:

- **A failed Verify execution quotes the text.** The Robot logs UiPath's exception message, at Error. For secure text
  it says only "Masked due to SecureString usage." For plain text it holds both the text it expected and the text it
  found. The Bridge never passes that message on to Reparo.
- **At the Verbose level, the Robot logs every activity's arguments and variables.** To keep an activity's values out,
  start its name with `Private:`. Activities with a **Private** tick box do that when you tick it. This only concerns
  UiPath's log: it doesn't make an Event secret.

## What leaves the machine

Nothing goes to Reparo until a failure does. Then the Bridge connects to the Base URL with the Robot key and sends:

| What | Secrets in it |
| --- | --- |
| The names of the Process, its Activities and its Events | What you wrote in the names |
| The UI log: for each Event so far, its action, element, window title, input, and what the element showed before and after | `***` for a Secret Event's input and states; in clear for the others |
| The failed Event and the kind of failure | Never UiPath's message |
| The Variables declared on Reparo Process | In clear, except those that [stay in the run](building-a-process.md#variables) |
| The Process model: by default, the workflow file | In clear, except the values in a Secret Event's body and the defaults of Variables that stay in the run |
| Screenshots of one monitor, while Reparo repairs the screen | Everything the screen shows |
| Whether each of Reparo's clicks and keys worked, and why the Bridge stopped a repair | None |
| After a repair, whether the run succeeded | None |

With the [Process model format](building-a-process.md#what-reparo-reads-of-your-workflow-file) `bpmn` or `compact`,
Reparo gets the names, and the values of a Reparo Switch's cases, instead of the workflow file. No annotation,
selector, expression or default leaves the machine in it.

Use an `https://` Base URL, so that nobody on the network can read any of this.
