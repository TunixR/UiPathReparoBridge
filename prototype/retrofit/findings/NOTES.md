# Retrofit prototype: findings (ReparoHome#84)

PROTOTYPE, throwaway, never merged. It answers: should the UiPath Bridge ship a tool that adds its blocks to an
existing workflow, and what would it fill in?

## What was built

- `Retrofit/Retrofitter.cs`: one transform over the workflow's XAML (System.Xml.Linq, no UiPath reference). It returns a
  report of WRAP, MOVE, JOIN, MERGE, RENAME, CHECK, REFUSE and FILL lines.
- `Retrofit/Cli`: `reparo-retrofit <project> [file.xaml ...] [--out <folder>]` on that transform. It never overwrites the
  author's file. In a REFramework project with no files named, it takes `Framework\Process.xaml` only.
- `Bridge/RetrofitCommand.cs`: "Add Reparo blocks", a Studio wizard on the same transform. It shows the report in a
  window and saves `<file>.retrofit-report.txt` beside the project.
- `Bridge/Blocks.cs`, `Rules.cs`, `Designers.cs`: new Reparo While (`Condition`, `CheckFirst`) and Reparo Switch
  (`Expression`, cases, Default) stubs, with rules and designers, so While, Do While and Switch convert as For Each does.
- `Inputs/gen84.py`: a filled-in REFramework `Process.xaml` (template 25.10.1, Windows) with one of each shape. The other
  input is ticket 46's plain SpendingApproval (`Native.xaml`, Classic activities).

## Results on the VM (Studio 25.10, UIAutomation 25.10.16)

- **Wizard placement.** "Add Reparo blocks" appears as a button on Studio's Design ribbon (`01`).
- **CLI, REFramework `Process.xaml`.** 14 Activities, 19 Events, 1 Subprocess, 2 If, 1 For Each, 1 While, 1 Switch, 12
  Variables (`cli-ref.txt`). Studio opens it, every designer renders (`02`–`08`), and Validate gives exactly the two
  errors the report announced:
  - the refused Break, now inside a Reparo For Each: UiPath's own rule;
  - the refused Parallel: the Bridge's rule.
- **What renders:**
  - The Use Application card stays around its Activities.
  - The Try Catch around two clicks stays around an Activity, with its Catch untouched (`04`).
  - The Do While becomes a Reparo While with the badge "checks after each pass" (`03`).
  - The Switch keeps its 2 cases and Default; `ReparoCase` reads its Value from `x:Key` (`05`).
  - The For Each over an expression gets `attachment_list` and a Prepare Event (`06`).
  - The PIN Event carries the Bridge's "Secret: types secure text" badge.
  - Notify becomes an uninstrumented Subprocess, and the Parallel stays in place (`08`).
- **Defaults.**
  - Opted-in files with no UI activity are refused unchanged (`cli-ref-opt-in.txt`).
  - The whole-project run refuses Main (State Machine) and the Flowchart files.
- **CLI, Native.** 7 Activities, 14 Events, the shape of ticket 46's hand-built version (`cli-native.txt`).
- **Wizard on both files.**
  - The trace and the saved file give the same tree and report as the CLI (`tree-wizard-*.txt`,
    `wizard-*.retrofit-report.txt`), and Validate gives the same two errors.
  - One Undo restores the original exactly: saved and diffed on Native.
- **A Studio quirk the real tool must handle.**
  - Setting the builder's `Implementation` to the Reparo Process left an empty Sequence (`09`), so the wizard keeps
    the file's root Sequence and makes the Reparo Process its only child.
  - The canvas then keeps showing Studio's empty wizard insertion container until the tab is reopened (`10`, `11`).
    The model, Save, Validate and Undo all see the retrofit.
  - Returning `false` from the wizard keeps Studio from inserting that container.
- **Input lesson.** Hand-written Modern activities with guessed `Version` values (`V2`, `V3`) don't load ("Failed to
  create a 'Version' from the text 'V3'"). Without them, the activities take their defaults.

## Read-then-Assign

`Assign amount = CInt(raw)` after a read joins the next UI Event, as decided ("Get Text category" in REF, "Get Text
budget" in Native). That's right for the Continuation (ADR 0003): an Event's non-UI activities run before its one UI
activity, so a Continuation at that Event reruns them. Ticket 46's hand-built version grouped it with the read. The
difference is only in how it reads.

## Decided with the owner

1. **Try Catch and Retry Scope around several UI activities.** The author's Catch handles what fails in its Try, and
   Reparo handles nothing inside it. The tool keeps the wrapper around the Reparo Activities, turns `Recoverable` off
   on what it holds, and warns in the report in case that isn't what the author meant. The prototype still leaves
   `Recoverable` on, so Reparo acts first there.
2. **Non-UI activities with no UI Event after them** get an Event of their own (`<context>: steps (retrofit)`, logged
   as `none`), so a Continuation at it reruns them. The prototype still joins them to the Event before.
3. **Break and Continue** get Reparo counterparts, with the new Reparo While and Reparo Switch blocks.
4. **A loop Variable without a Default** gets a "Reset X (retrofit)" Assign of `Nothing` at the start of each pass.
