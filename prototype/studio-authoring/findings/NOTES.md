# Studio authoring: findings (ReparoHome#83)

PROTOTYPE: throwaway, never merged. Built and run on Studio 25.10.19 (Windows, VB project, `net6.0-windows`).

## The question

How does a process author build a Process with the Bridge's blocks in Studio, and what does Studio check? That covers:

- the designers and toolbox icons for Process, Activity, Event, If, For Each and Subprocess;
- the validation messages collected on the map;
- the layout and validators of the Reparo tab in Project Settings;
- `Recoverable` as an expression.

## What the owner chose before the build

- Designers: WPF containers. Each block is an `ActivityDesigner` with drop zones and badges.
- Validation: all inline. Each rule is a WF `Constraint` on its block, so Studio's own Validate (Shift+F8), the red and yellow marks and the Error List show it, and an error blocks Run.
- `Recoverable`: an expression, `InArgument<bool>`, default `True`.

## Decided with the owner after the build

- An app scope (a card) inside an Event stays an error, as ReparoHome#65 settled for Events, Activities and scopes. It replaces the earlier "warning unless it only attaches".
- For Each takes expressions, like UiPath's own For Each: `Over` is the list and `Item` the Variable each item goes in, and both must name Process Variables. Under the prototype's strings, ST-USG-009 called them unused.
- The "can't be carried" warning covers every type outside the round-trip list from ReparoHome#48, a project's own classes included.
- The Subprocess designer keeps setting Instrumented from a literal path's file: on when the file holds a Reparo Process, off when it holds none, and left alone for an expression path or a file it can't read. The mismatch error stays as a backstop for a file changed outside Studio.
- Two additions for the real package: dropping a Reparo Process adds a starter Reparo Activity with one Reparo Event, and Asset folder becomes a picker of Orchestrator's folders.

## What was verified

| Piece | Result | Evidence |
| --- | --- | --- |
| Six designers render, with letter icons, drop zones and badges | Yes | `designers-main.png` |
| Process badges: case id, Variables, "kept live" count | Yes | `designers-main.png` |
| Activity badges: "Recoverable when …", "Task: …" | Yes | `designers-main.png` |
| Event badges: "Secret", "Secret: types secure text" | Yes | `designers-main.png` |
| If: condition box, Then and Else columns | Yes | `designers-main.png` |
| For Each: "For each [Item] in [Over]" pickers from the Process's Variables | Yes | `designers-main.png` |
| Subprocess badge "Instrumented: its own run" / "Uninstrumented: this Event's failure" | Yes | `designers-subprocess-properties.png` |
| Properties panel: a "Reparo" group, `Recoverable` and `Recovery task` as expression boxes | Yes | `designers-subprocess-properties.png` |
| Activities panel: a "Reparo" category with the six blocks and icons | Yes | `activities-panel.png` |
| Main.xaml, a correct Process, gets no Bridge message | Yes | Validate Project |
| Bad.xaml: every Bridge rule fires on its case | Yes | `validation-marks.png`, `errors.png` |
| Reparo tab in Project Settings: four sections, Run and Debug columns | Yes | `settings-tab.png` |
| Its validators: a bad URL and Connect attempts 0 are marked red | Yes | `settings-validators.png` |
| `ProjectPropertiesService.GetProjectDirectory()` gives the project folder at design time | Yes | `trace83.log` on the VM |

Bad.xaml's Error List, with the case each message belongs to:

| Case | Severity | Message (start) |
| --- | --- | --- |
| E1 a log outside any Event | Error | 'Log E1 …' is outside any Reparo Event. |
| E2 an Event outside an Activity | Error, twice | A Reparo Event goes inside a Reparo Activity. / '…' sits outside a Reparo Activity. |
| E3 a UiPath If in an Event's body | Error | 'If' holds activities of its own. |
| E4 an Invoke Workflow File in a plain Event | Error | … put it in a Reparo Subprocess instead. |
| E5 a card in an Event | Error | 'Use SpendApp inside' can't sit in an Event's body. |
| E6 a UiPath activity loose in an Activity | Error | 'Log loose' is outside any Reparo Event. |
| E7, E8 Instrumented set against the invoked file | Error | Shown on the first Validate; gone after the designer opened the file (see below). |
| E9 two activities in a Subprocess | Error | A Reparo Subprocess holds exactly one Invoke Workflow File, and nothing else. |
| E10 For Each over a non-list | Error | Variable 'n' (Int32) isn't a list. |
| E11 For Each item of the wrong type | Error | Variable 'n' is Int32, but the items of 'reqs' are String. |
| E12 an Activity outside any Process | Error | A Reparo Activity goes inside a Reparo Process. |
| W1 two actions in one Event (also through a Try Catch) | Warning, ×2 | This Event holds 2 actions … It logs only the one that succeeds. |
| W2 a Secret Event that uses a sent Variable | Warning | This Secret Event uses Variable 'budget', which is sent to Reparo in clear. |
| W3 an expression invoke path | Warning | The invoked path is an expression, so Studio can't check Instrumented. |
| W4 an uninstrumented Isolated invoke | Warning | The Bridge may not get the original exception type back. |
| W5 Variables that can't be carried | Warning, ×2 | Variable 'approveButton' (UiElement) / 'anything' (Object) can't be carried to Reparo. |

UiPath adds five errors of its own on Bad.xaml: "This activity must be inside a Use Application/Browser activity", on Modern activities that have no card around them.

## What the Workflow Analyzer adds

`validation-messages.md` lists the analyzer's results, from `UiPath.Studio.CommandLine analyze`. Four of them bear on the Bridge:

- ST-SEC-008, an Error on Main.xaml: "SecureString variable used outside of the creation scope". A SecureString Variable declared on a Reparo Process and typed in a nested Event trips it.
- ST-USG-009 calls `req` and `reqs` unused, because For Each names its Variables as strings, not as expressions.
- SY-USG-015 already warns on an expression invoke path, the same case as W3.
- UI-DBP-031 (no verification on UI activities) fires on every Click and Type. It's UiPath's default rule, not the Bridge's concern.

## What wasn't verified

- A run. The blocks' runtime is a stub (For Each runs its body once); #83 asks only about authoring.
- A C# project. Every expression here is VB.
- Studio's "Validate File" on a project not yet saved, or with the Workflow Analyzer's "enforce" governance.
- Dragging a block from the Activities panel onto the canvas. The workflows were generated as XAML, then opened.
- Undo and redo of the Instrumented value the Subprocess designer sets.

## Gotchas

- A block that holds children needs `[ContentProperty]`, or Studio fails to load the XAML with "Could not find member 'Implementation'".
- A `WorkflowItemsPresenter` spacer built in code must be a sealed `DataTemplate` (`t.Seal()`), or the designer throws.
- Studio's designer DLLs (`System.Activities.Presentation*`) come from Studio's folder, referenced with `Private=false`. The `UiPath.Workflow` package doesn't ship them.
- A constraint reports on the block that owns it. A message about a UiPath activity, such as E6, therefore lands on the nearest Bridge block, not on the activity itself.
- E2 fires twice: once from the Event's own rule, once from the Process's walk over what sits between Activities.
- The Subprocess designer sets Instrumented from the literal path's file as soon as it opens, so E7 and E8 show only until the file is open. They stay as a backstop for a file edited outside Studio. Opening Bad.xaml leaves it dirty.
- The two selectors (Process model format, Type method) show empty although `DefaultValue` is set: `SingleValueSelectorDescription` seems not to apply it on a new project.
- The analyzer CLI refuses a project that Studio has open, so `analyze83.ps1` analyzes a copy.
- Action, read and check are told apart by type name (a Target or Selector property; `Check|Verify|Exists|WaitState`; `Get|Extract|Find|Read`). It's a heuristic.
- The "can't be carried" warning covers every type outside #48's round-trip list, so a project's own classes trip it too.

## Files

- `Bridge/`: the package `Reparo.UiPathBridge.Activities` 0.0.1-proto.83.3: `Blocks.cs`, `Rules.cs` (constraints), `Designers.cs` (designers, icons, metadata) and `Settings.cs` (the Reparo tab).
- `Process/gen83.py`: writes Main.xaml (a good Process), Report.xaml, Helper.xaml and Bad.xaml (one case per mistake).
- `vm/`: the scripts that build on the VM, set up the project, restart Studio, run the analyzer, and take screenshots and clicks.
