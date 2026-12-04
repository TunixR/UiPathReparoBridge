# Building a process

You mark up a workflow file with three blocks. The UiPath activities inside them run as they did before.

| Block | What it holds |
| --- | --- |
| Reparo Process | The whole process |
| Reparo Activity | The Events that together reach one part of the goal |
| Reparo Event | One action on an application, with the checks around it |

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

Activities run in order, and so do the Events inside each one.

## Nesting

- A Reparo Event goes in a Reparo Activity, and a Reparo Activity in a Reparo Process. No block goes inside
  another of its kind.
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

Checks, such as Check App State, can go in the same Event as the action they belong to.

## Names

A block's name is its display name. Say what the block achieves, not how it does it. The name then stays true
when the screen changes.

| Block | Write | Not |
| --- | --- | --- |
| Reparo Process | Approve a spending request | Main |
| Reparo Activity | Open the request | Sequence 2 |
| Reparo Event | Confirm the approval | Click the green button |

## Exceptions

An exception in an Event that nothing inside it catches leaves Reparo Process unchanged. Your own Try Catch
around Reparo Process gets the same exception as before.
