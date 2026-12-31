# Design patterns

The patterns the Bridge's C# follows. A review enforces them. Type names are suggestions; the split
between Core and Activities is not.

## Blocks: Composite

Each block states its **shape** (Sequence, Choice, Loop, Task or Jump) and its **arms**, once, in its own
class. The Process definition is built from that, and everything else reads the definition or the arms:
the model export, Continuation, the nesting rules, the designers. A new block is a new class, and no list
of block types has to learn it.

- `Shape` and `Arms` are internal, or Studio saves them into the author's workflow file.
- One walker over public properties builds the definition, at run time and in Studio's validation.
  Workflow's `GetActivities` throws inside a validation constraint.

## Moving through a run: Template Method and Mediator

One base class schedules every child of every block, always with a fault callback. Blocks fill in only how
they choose an arm or a pass. A failure passes every block uncaught, so UiPath's error trace names the
activity that failed. Only Reparo Task catches one, and only to hand it to Reparo.

Run holds at most one **resume point**: a Task and its passes, the end of the Process, out of a loop, or
a loop's next pass. A Continuation, `process_finished`, Reparo Break and Reparo Continue only set it.
When a block starts and after each child, the base class asks Run for the next step if there is a
resume point: enter this arm at this pass, take the next pass, or complete.

- Ask again at each block. A card between two blocks may run its Activities again or go on to the next,
  so a path worked out in advance goes wrong.
- Choosing the step is plain code in Core, tested without Workflow.
- Restore the Variables when the run turns back down towards the Task. A card writes its Out arguments as
  it closes, and would overwrite Variables restored earlier.

## What a UiPath activity is: Adapter

One catalogue in Core says whether an activity is a card, a wrapper, a check, a read or an action, and
which of its properties are inputs. It reads a small interface with two adapters: a live activity (in
Activities) and a XAML element (in Core). The UI log, Secret Tasks, the `xaml` model, the validation, the
designers and the retrofit all ask it.

One test reads the same workflow through both adapters and expects the same answers. They tell a read
from an action in different ways: the live one looks for Out arguments, and the XAML one looks its type
up in the catalogue's outputs, because XAML writes an output as it writes an input.

## Text that may hold a secret: Value Object

A payload field that can hold a secret has its own type, which only the Event can make, masked as it's
read: a Task may turn out to be Secret only once the run reaches its element. The `xaml` model masks text
inside a file instead, from the catalogue's input properties.

The banned-API analyzer stops `Exception.Message` and `Exception.ToString()`. It misses `$"{e}"`, so a
review looks for that.

## Outcomes and codes: enums

Outcomes, failure kinds and codes are enums, and become text in one `switch` each. One function works out
the outcome when the run ends. A missing case stops the build (CS8509 is an error, CS8524 is off), so leave
out the `_` case. A `switch` statement must list every case and also have a `default` (IDE0010). The compiler
can't check records this way: use them only for data that goes with an answer.

## Rules, settings and failure types: tables

Each is one row of one table, and adding one is adding a row.

- **Validation rules:** code, severity, check. One constraint on the blocks' base class runs them all. A
  rule reports only on its own block, so nothing is reported twice. The runner catches a rule that throws,
  which would otherwise stop the validation of the whole file. The UiPath Robot runs the constraint too, before
  each run, so a workflow in a test must be one Studio accepts. A code has one entry in the guide's
  `messages.md`, and CI checks both ways. The retrofit's report codes have a table of the same form.
- **Settings:** the Reparo tab, the reading, the check and the error text all come from the row. The Robot
  key has its own code, because it is never in the tab.
- **Recovery actions:** a Modality's row has the definition Reparo gets and the code that performs the action.
  Reparo asks for an action by its name, so a name is unique across the Modalities.
- **Failure types:** one row per type name. One function walks the inner exceptions, outermost first, and
  their base types. The first type with a row decides. The two UI catch-alls decide only when no type has a
  row, and a business exception is not a Failure. A UI row also has the sentence Reparo gets, which
  ends with the name of the type UiPath threw.

## Mouse actions: smart constructor

The mouse takes only an aimed point, and making one runs every check on the target. `drag` aims both ends
before the button goes down. Held keys are kept as whole keys, with their `Extended` flag.

## Smaller rules

- **Bad settings:** the run has no Recovery client, and only Run knows. No block asks whether Reparo is
  configured.
- **The wait** uses Workflow's `AsyncTaskCodeActivity`, and returns when it is canceled. If the
  cancellation escapes, the run never ends as canceled.
- **Log ids:** Run adds them to every line.
- **Carried types:** the Variables codec alone says what can be carried, also to the validation.
- **Expression boxes:** one helper builds them for every designer.
