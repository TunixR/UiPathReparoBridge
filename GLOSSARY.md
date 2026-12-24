# Glossary

**Reparo-wide terms live in home's
[`GLOSSARY.md`](https://github.com/TunixR/ReparoHome/blob/main/GLOSSARY.md)** (private;
`../ReparoHome/GLOSSARY.md` in a local clone): Robot, Bridge, Platform, Process, Process name, Task,
Task id, Event, Event id, Activity, Variables, Process model, UI log, Completion check, Run outcome,
Modality, Observation, Recovery action, the kinds of Failure, Recovery, Continuation and the rest. They bind
this repo. This file adds only what is particular to UiPath and this Bridge, and contradicts
nothing there.

A bare term always means home's. When this repo means UiPath's own concept under a word home also
uses, it writes "UiPath" in front: a UiPath activity is not an Activity. Code is exempt where
UiPath's own type names the thing, such as `System.Activities.Activity` or `CodeActivity`.

## Running

**UiPath Robot**: UiPath's executor, which runs UiPath processes on a machine. It is the Robot for
UiPath, whether or not the process it runs uses the Bridge. Orchestrator also calls a robot account
or licence a robot; write "robot account" for that sense.

**Job**: UiPath's word for one run of a process by a UiPath Robot.

**Stop** and **Kill**: Orchestrator's two ways to end a job early. A Stop only asks: it raises the
flag UiPath's Should Stop activity reads, and the job shows Stopping until the workflow ends by
itself. A Kill cancels the workflow, and the UiPath Robot ends the Executor a few seconds later
whether or not it finished. Either one stops the run before its end; neither is a Failure.
_Avoid_: abort (the Robot's message that ends a Recovery), cancel (alone)

**Healing Agent**: UiPath's fixer of a UI problem inside one Modern UiPath activity, on the same
screen. A problem it heals never stops the run, so it is never a Failure and never reaches Reparo.
Its work is healing; Reparo's is a Recovery.
_Avoid_: recovery, recover (for Healing Agent's work)

## Building a process

**UiPath activity**: UiPath's executable block in a workflow, identified within its workflow file
by its `IdRef` (such as `NClick_1`). It is not an Activity. Every UiPath activity in a Process sits
inside a Reparo Task, except a UiPath scope that holds Reparo Activities, such as a Use
Application/Browser card.
_Avoid_: activity (alone)

**Process project**: A Studio project of UiPath's Process type, beside Library and Test Automation.
It is not a Process: the Process is what the Bridge models from it.
_Avoid_: process (alone, for the project)

**Orchestrator process**: A package version of a Process project, deployed to an Orchestrator
folder so UiPath Robots can run jobs of it.
_Avoid_: process (alone, for the deployment)

**Workflow file**: One `.xaml` file of a Process project, rooted in a Sequence, a Flowchart or a
State Machine. A project's files are joined by Invoke Workflow File. A Process lives in one: a file it
invokes runs inside a Reparo Subprocess, as one Task of the invoking Process.
_Avoid_: workflow (alone)

**Coded workflow**: A C# workflow file in a Process project, with no XAML and no `IdRef`.

**UiPath variable**: A named value UiPath scopes to a container, a workflow file or the project.
The UiPath variables declared on Reparo Process are the Process's Variables. Any other UiPath variable is
not one of the Variables. One of the Variables that is or holds a `SecureString` is never sent to
Reparo: it keeps its value in the run.

**Use Application/Browser card**: UiPath's scope that opens or attaches to the application or browser
its UiPath activities act on, and may close it when it ends or fails. It may sit between Reparo
Process and the Reparo Activities it holds, never inside a Reparo Activity or a Reparo Task.
_Avoid_: scope (alone), application scope

**UiPath argument**: A workflow file's In, Out or In/Out parameter. It is not one of the Variables
unless the Bridge sends it as one.

## The Bridge's blocks

The UiPath Bridge's own UiPath activities, which give a Process its structure. Each block's Task id or
node id is its workflow file's stem and `IdRef`, such as `Main-ReparoTask_5`.

**Reparo Process**: The block that holds a Process and its Variables.

**Reparo Activity**: The block that groups the Tasks of one Activity.

**Reparo Task**: The block whose body is one Task. Its body holds only UiPath activities with no
body of their own, which a Sequence may group and a Try Catch or Retry Scope may wrap. It catches the UI failures that
nothing inside it resolved, so Reparo sees the screen before any UiPath scope around it closes an
application, and it continues the run after the Recovery.
_Avoid_: Reparo Event (its old name)

**Reparo Subprocess**: The Reparo Task whose body is one Invoke Workflow File, the only way a
Process runs another workflow file. Instrumented, the invoked file has its own Reparo Process, runs
as its own run and recovers its own UI failures; uninstrumented, a UI failure inside it is this
Task's.
_Avoid_: invoke Task, nested Process

**Secret Task**: As home defines it. Here, a Reparo Task whose `Secret` setting is on, or whose
body holds a UiPath activity that types secure text or types into a password field; the process
author can't turn the second kind off.

**Reparo If**, **Reparo Switch**, **Reparo For Each** and **Reparo While**: The only control flow
between Tasks: two exclusive gateways (on a condition, or on a value with one arm per case and a
Default) and two loops (over a list that is one of the Variables, whose item is also one of the
Variables, or while a condition holds, checked before or after each pass).

**Reparo Break** and **Reparo Continue**: Leave the innermost Reparo For Each or Reparo While around
them, or start its next pass. They sit between Tasks, never in one.
_Avoid_: Break, Continue (alone: UiPath's own, which only UiPath's loops take)

## What an Event records

**UiPath UI activity**: A UiPath activity with a UI target. The Bridge sorts each one by what it
does, not by its type: an action, a read (it takes a value off the UI) or a check (it only tests
the UI, and is never logged).
_Avoid_: UI activity (alone: an Activity is home's)

**Logged UiPath activity**: The one UiPath activity an Event records in the UI log: its action
that succeeded, else its last read that succeeded. An Event with neither is logged as `none`, and
a second action that succeeds is a Process bug. A Classic action with ContinueOnError on counts as
one too, though it is never logged.
_Avoid_: logged call (the Playwright Bridge's word)

## Other UiPath words

**Execution logs**: The logs a UiPath Robot writes, including what the Log Message activity adds.
They are not the UI log.

**REFramework**: UiPath's Robotic Enterprise Framework, a State Machine template for processes
that work through Transactions one by one. It retries a Transaction that ends in a System
exception, and reinitialises its applications first.

**Transaction**: One item of work REFramework hands to its `Process.xaml`, from an Orchestrator
queue or another source of data. Processing it once is one run of the Process. A retry processes
it again, so it is a new run.
_Avoid_: transaction item (alone), queue item (only one source of Transactions)

**System exception**: REFramework's name for any failure that isn't a business exception; it
covers Process bugs and Environment failures alike, so it is not an Infrastructure failure.

**Business exception**: A `BusinessRuleException`: a business rule the process rejects, an outcome
it expects, not a Failure.

**UiPath action** and **UiPath task**: Action Center's human work items. Neither is a Recovery
action or a Recovery task.

**UiPath Project Settings**: The values a UiPath package adds to a Process project's Project
Settings, kept separately for Debug runs and for Run (a published package's runs). They ship inside
the published package, in plain text. The Bridge's settings are its own tab there.
_Avoid_: project.json settings

**Credential asset**: An Orchestrator asset that holds a username and a password, which a UiPath
Robot reads from the job's Orchestrator folder.
_Avoid_: credential (alone), secret

**UiPath trigger**: What starts a job or a handler, such as a UI event trigger or an Orchestrator
event trigger. It is never an Event.
