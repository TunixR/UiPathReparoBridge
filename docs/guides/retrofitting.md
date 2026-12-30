# Retrofitting an existing workflow

A retrofit puts Reparo's blocks in workflow files you already have, and tells you what is left to do. Your UiPath
activities and their targets stay as they were. There are two ways to run it, and both add the same blocks and give the
same report:

- **[Add Reparo blocks](#in-studio)**, a button in Studio, changes the file you have open.
- **[`reparo-retrofit`](#from-the-command-line)** takes a whole project, writes copies and never touches your own files.

## In Studio

1. Install the Bridge's package in the project.
2. Open the workflow file, and click **Add Reparo blocks** on the Design ribbon.
3. Read the [report](#the-report), which opens in a window of its own. Studio doesn't keep it, so copy what you need.
4. Do what the report asks, and validate.

Reparo Process goes in a Sequence, because Studio wants one at the top of the file. One Undo takes all of it back, and
nothing is on disk until you save.

When a workflow file invokes others, do those first and save them: Instrumented is on only for a file that already has a
Reparo Process on disk.

If the file is also open in Studio's text editor, go to the designer's tab before you click the button. In the
text editor's tab, Studio offers to create a new Sequence instead: close that dialog. After you save, the text editor still has the old
text and says "This file has been modified in another tab". Click **Refresh document** there before you edit.

## From the command line

```
reparo-retrofit <project folder> [file.xaml ...] [--out <folder>]
```

There is no release yet. Until there is, build it from this repository with the .NET 10 SDK: write
`dotnet run --project src/Reparo.UiPathBridge.Retrofit --` in place of `reparo-retrofit`.

1. Install the Bridge's package in the project, so that Studio knows the blocks.
2. Run `reparo-retrofit` on the project's folder. With no file named, it takes every workflow file. A path is relative to
   the project's folder.
3. Read the [report](#the-report).
4. Look at each copy, and put it in the project in place of your file. Keep yours, or have it in source control.
5. Open it in Studio, do what the report asks, and validate.

The copies go in a folder next to the project, named after it with `.retrofit` at the end, or in the one you give with
`--out`. A copy that is there already is never overwritten.

It exits with 0 when it wrote at least one copy, 1 when it wrote none, and 2 when the command or the folder is wrong.

## What it does

```
Sequence "Approve a request"                 Reparo Process "Approve a request"
  Use Application/Browser 'Spending'           Use Application/Browser 'Spending'
    Sequence "Open the request"                  Reparo Activity "Open the request"
      Log Message 'Opening'                        Reparo Task "Open the request"
      Click 'First row'                              Log Message 'Opening'
                                                     Click 'First row'
    If "Over budget?"                            Reparo If "Over budget?"
      Sequence "Reject it"                         Reparo Activity "Reject it"
        Click 'Reject'                               Reparo Task "Reject it"
                                                       Click 'Reject'
```

| Yours | With the blocks |
| --- | --- |
| The outermost Sequence | Reparo Process |
| A Sequence you named | Reparo Activity. Inside another one, it groups Reparo Tasks |
| A UiPath UI activity | A Reparo Task around it |
| An Assign or Multiple Assign right after a read, such as a Get Text, that saves what it read in UiPath variables | In the read's Reparo Task |
| Any other UiPath activity | In the Reparo Task of the next UiPath UI activity, or in its own when none follows |
| If, Switch, For Each, For Each Row, While, Do While, Break, Continue | The Reparo block for it |
| Invoke Workflow File | A Reparo Subprocess around it. Instrumented is on when the file has a Reparo Process, or gets one in the same run of `reparo-retrofit` |
| A Use Application/Browser card or another scope | Stays, around Reparo Activities |
| A Try Catch or Retry Scope | See [Try Catch and Retry Scope](#try-catch-and-retry-scope) |

**An Assign that saves a read in an argument stays out of the read's Reparo Task.** When a repair continues the run after a
Reparo Task, nothing in that Task runs again. Reparo can give a Variable on Reparo Process its value, but it never gets
an argument, so the argument would stay empty.

**A UiPath variable that only one Reparo Task uses stays in that Task**, with its default. It starts again each time the
Task runs, and Reparo doesn't get it. This is the text a Get Text reads, when the next Assign makes a number of it:

```
Sequence "Read the amount"                   Reparo Task "Read the amount"
  variable text                                Sequence
  Get Text 'Amount'        → text                variable text
  Assign 'Keep it'         amount = CInt(text)   Get Text 'Amount'        → text
                                                 Assign 'Keep it'         amount = CInt(text)
```

It moves all the same when that would change its value: when it has to last from one pass of a loop, or one try of a Retry
Scope, to the next, or when its default is an expression that something before it can change.

**The other UiPath variables move onto Reparo Process**, and are Variables that Reparo can see from then on:

- One that starts with a value, or that is in a loop, gets an Assign where its scope starts, so it starts as it did
  before.
- One whose name is taken gets a new name, such as `text_2`, in the expressions that use it too.
- One that a For Each counts its passes in, its CurrentIndex, is counted by Assigns.
- A Reparo For Each needs a Variable for its list. When yours goes over an expression, or is a For Each Row, a new
  Variable gets the list just before the loop. Reparo can't see a table's rows, so the report asks you to check each For
  Each Row.

It never changes your Workflow Analyzer settings.

### Files it leaves alone

It leaves alone a file that starts with a Flowchart or a State Machine, that already has Reparo blocks, or that has
no UiPath UI activity. The report says which.

### REFramework

In a REFramework project `reparo-retrofit` takes only `Process.xaml`, the file that does the work of one Transaction.
Name other files to have them too. In Studio, click the button only in that file. [REFramework](reframework.md) says
what is left to set there, and how Reparo and REFramework's retries work together.

## The report

Each line has a code, which [Messages](messages.md#in-a-retrofit-report) explains, and says what it asks of you:

| Word | What it means |
| --- | --- |
| `REFUSED` | The file was left alone, and why |
| `REBUILD` | Studio marks this activity until you [rebuild it](#rebuild-by-hand) |
| `CHECK` | It works, but not as you may expect. Read it before you run the file |
| `FILL` | Only you know this. See [Fill in](#fill-in) |
| `DONE` | What changed, for you to know |

### Fill in

- **Names.** Reparo reads them to understand the process. A made-up name ends in `(retrofit)`: replace each one. See
  [Building a process](building-a-process.md).
- **Recoverable.** Turn it off where Reparo must not act, such as after a payment. See
  [Recoverable](failures.md#keeping-a-failure-from-reparo-recoverable).
- **Secret.** Turn it on for each Reparo Task that types or reads what Reparo mustn't have. The report lists the Tasks
  with a name that looks like one, but it can't know them all. See [Secrets](secrets.md#secret-tasks).
- **Arguments.** Reparo never gets one. If it should see a value, give Reparo Process a Variable that starts with it.

### Rebuild by hand

These stay as they were, because no block can replace them:

- A Parallel, Parallel For Each or Pick, and a Flowchart or State Machine inside the file. Put their steps one after
  another, or in Reparo Ifs and loops.
- An Else If. Use a Reparo If inside the Else of another.
- A Repeat Number Of Times or a For Each File in Folder, a loop with MaxIterations, and a While or Do While with
  CurrentIndex. Use a Reparo For Each or Reparo While, and a Variable that counts.
- A Check App State with something in its arms. Leave the arms empty and give its result to a Reparo If.
- A card or another scope with nothing in it.
- A Break or Continue in an If inside a Catch or Finally, or in anything else on this list. For a Catch, set a Variable
  there, and test it in a Reparo If after the Try Catch.

Validate the project: Studio shows an Error for each of them, and for nothing else that the retrofit wrote. It may show
Warnings too, such as for an invoked file whose path is an expression.

## Try Catch and Retry Scope

**Around one UiPath UI activity**, it goes inside the Reparo Task. It acts first, and Reparo gets only what it doesn't resolve.

**With a fallback in the Catch**, it goes inside the Reparo Task too, when the Try ends with its only UiPath UI activity
and no Catch has more than one: [only one of the two succeeds](building-a-process.md#one-action-per-task). Reparo gets
the failure when the fallback fails too.

**Around several that may all succeed**, no Reparo Task can hold it, so it stays around Reparo Activities. **Recoverable** is off in them, so
your Catch or your retry gets each failure as it did before, and Reparo gets none. The report warns about each. To have
Reparo try first, turn Recoverable on in them: your Catch or retry then acts only when Reparo gives up.

## SecureString Variables

A SecureString that more than one Reparo Task uses moves onto Reparo Process with the other UiPath variables. Reparo
never gets its value. But a repair may continue the run at a Reparo Task past the one that filled it, and it is then
empty. The report names the Reparo Tasks that use it:
[get the secret again in each](secrets.md#fetch-a-secret-in-the-task-that-types-it), and declare the variable there.
Until you do, Studio's Workflow Analyzer also reports it (ST-SEC-008).

## ContinueOnError

An activity with ContinueOnError on never fails, so Reparo never sees its failure. The retrofit keeps the setting, and
the report names each UiPath UI activity that has it. Turn it off where a failure matters.
