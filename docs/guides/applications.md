# Applications

Modern UiPath activities work inside a Use Application/Browser card. Reparo's blocks go inside the card, and the
activities in each Reparo Event take their application from it, as they do without Reparo.

## Where the card goes

Put the card around Reparo Activities:

```
Reparo Process "Approve a spending request"
  Use Application/Browser 'Spending'
    Reparo Activity "Open the request"
      Reparo Event "Open request 104"
        Click 'Open request 104'
      Reparo Event "Read the budget"
        Get Text 'Remaining budget'
    Reparo Activity "Approve the request"
      Reparo Event "Confirm the approval"
        Click 'Approve'
```

When the click on Approve fails, the card is still running, so Reparo sees and repairs the screen that failed. The
run then goes on in the same application.

Don't put a card inside a Reparo Event: it would close the application it opened before Reparo sees the failure.

## Open the application in an earlier Event

You can also open the application in an Event of its own, and have each card only attach to it:

```
Reparo Process "Approve a spending request"
  Reparo Activity "Open the application"
    Reparo Event "Start the spending application"
      Start Process 'Spending'
  Use Application/Browser 'Spending'            Open: Never  Close: If opened by App/Browser
    Reparo Activity "Open the request"
      ...
```

- Set the card's **Open** to Never, and don't set its **Close** to Always. The card then waits for the application's
  window and leaves the application open when it ends.
- Nothing closes the application for you any more. Close it yourself, also when the run fails.

Choose this when Reparo may need to go back to an Event in an earlier Activity. The next section says why.

## Where the run goes on

After a repair, Reparo names the Event the run goes on at. What happens to the card depends on where that Event is:

| The run goes on at | The card |
| --- | --- |
| The failed Event, or another Event in the same Reparo Activity | Keeps running |
| An Event in a later Reparo Activity of the same card | Keeps running |
| An Event in an earlier Reparo Activity of the same card | Ends and starts again |
| An Event after the card | Ends, as it normally does |
| An Event before the card | Ends, and starts again when the run reaches it |

**Going back to an earlier Activity of the same card is a known limitation.** If the card opened the application,
it closes it and opens it again, and what Reparo repaired on the screen is lost. The activity that failed may then
fail again, and Reparo gets only one failure per run. A card that only attaches starts again too, but the
application stays open and keeps the repair. A card whose Close is Always closes the application even if it only
attached.

The card keeps running after all when one Reparo For Each, Reparo While, Reparo If or Reparo Switch inside it holds both
Activities, because that block goes back by itself.

## Loops and cards

A loop may go inside a card, and a card inside a loop. Use Reparo For Each or Reparo While, as everywhere in a
Reparo Process.

- **A loop inside a card** can go on at any of its passes without ending the card.
- **A card inside a loop** starts and ends in each pass, as it does without Reparo. When the run goes on in another
  pass, the card ends and starts again for that pass.

To keep the application open from one pass to the next, put the card around the loop:

```
Use Application/Browser 'Spending'
  Reparo For Each "Each request"                Over: requests  Item: request
    Reparo Activity "Approve the request"
      ...
```

## A card inside another

```
Use Application/Browser 'Spending limits'
  Reparo Activity "Check the limit"
    Reparo Event "Read the limit"
  Use Application/Browser 'Spending'
    Reparo Activity "Approve the request"
      Reparo Event "Confirm the approval"
  Reparo Activity "Check the limit again"
    Reparo Event "Read the limit left"
```

Each card follows the table above. When "Confirm the approval" fails in the inner card:

- If the run goes on at "Read the limit left", the inner card ends and the outer one keeps running.
- If it goes on at "Read the limit", both cards end, and the outer one starts again.

When a run goes on later in the outer card, past an inner card it hadn't reached, that inner card still starts and
ends, and none of the Activities in it run. It needs its application, so it fails if it can't open it or attach to it.

## Resize window

Set **Resize window** to None on a card that holds Reparo's blocks. The card resizes the window each time it starts,
so a card that starts again undoes a change Reparo made to the window.
