# Agent notes

The UiPath Bridge: the package of UiPath activities that makes UiPath Robots speak Reparo's robot
contract. Shared language, cross-repo decisions, skills and cross-repo work live in the private home
repo, [ReparoHome](https://github.com/TunixR/ReparoHome), cloned next to this one as `../ReparoHome`.

## Issue tracker

GitHub Issues on `TunixR/UiPathReparoBridge`, driven with `gh`. Maps, decision tickets and specs live
in home; only this repo's implementation tickets live here. Home's `docs/agents/issue-tracker.md`
says where each kind of issue goes and how children link across repos. This repo has no labels of its
own: don't apply triage roles (`ready-for-agent` and the rest) or `wayfinder:*` here. A ticket is
ready when it is open, unblocked and unassigned on its map's frontier.

## Domain

- Vocabulary: home's `GLOSSARY.md` binds this repo; [`GLOSSARY.md`](GLOSSARY.md) here adds only
  UiPath's terms and this Bridge's, and never contradicts it.
- Decisions: home's `docs/adr/`; a decision that binds only this repo goes in `docs/adr/` here.
- The robot contract: this repo speaks version 4. Until the cutover its reference is "Robot contract
  version 4" in [ReparoHome#128](https://github.com/TunixR/ReparoHome/issues/128), with the reasons in
  home's ADR 0006. The backend that speaks it is [ReparoRust](https://github.com/TunixR/ReparoRust),
  target branch `develop`; the Python backend (https://github.com/TunixR/Reparo) speaks version 3.

## File structure

In `src/`, a file goes in the folder of its subject; Core and Activities use the same folder names. A folder
doesn't change the namespace, except `Vision`: authors' workflow files name the blocks' namespace, and a
namespace called `Run` or `Settings` would hide the class of that name.

## Build and test

`dotnet build` needs the .NET 10 SDK and works on any system. `dotnet test` needs Windows. The vision tests
(`Category=Vision`) take the mouse and keyboard: run them from a logged-on desktop and keep your hands off, or
leave them out with `--filter "Category!=Vision"`. Before you commit, run `dotnet format`. After you change a
package reference, commit the `packages.lock.json` files: CI restores only what they list.

`uv run pytest` runs the wire suite, on any system: a small .NET program that uses Core talks to FakeReparo, the
Playwright Bridge's stand-in for Reparo. To move to a newer FakeReparo, change the commit in `pyproject.toml`.

The end-to-end suite runs Processes with a real UiPath Robot, from the package built from the working tree:
`uv run pytest -m e2e`. Plain `pytest` leaves it out. It also runs the workflows in `examples/`, which the guide
shows. It needs a Windows machine with the .NET 10 SDK and a signed-in Studio 26.10 or later, with UiPath's command
line for the tests that use Studio: `npm install -g @uipath/cli @uipath/rpa-tool`. Studio's Orchestrator needs a
Credential asset `ReparoE2EPin` in the folder `Shared`, with the password `made-up-pin-7315`: SpendApp's PIN, not a
secret. Run the suite from the logged-on desktop and not as administrator, or the UiPath Robot refuses.

The REFramework tests build their project from the template the installed Studio ships. Half of them take their
Transactions from an Orchestrator queue: set `REPARO_E2E_QUEUE` to its folder and name, such as `Shared/ReparoE2E`.
The queue needs Auto Retry on and at least one retry, and nothing else may read from it. The suite fills it with a
Process, so it needs no Orchestrator credentials.

## Release

Push a tag such as `v0.1.0`, or `v0.1.0-trial.1` for a trial: it becomes the package's version. CI builds, tests
and packs it, then waits for the owner's approval in the `release` environment. Without a required reviewer in that
environment's settings, nothing waits.

Approve once `uv run pytest -m e2e` passes on the tagged commit. CI then drafts the GitHub Release with the package.
Fill in its "Verified on" block and publish it. The parity gaps come from `.github/release-notes.md`.

## Guide

The guide is for process authors: the README and flat pages in `docs/guides/`. The ticket that builds
a feature writes its page and adds it to the README's index.

## Design patterns

Before you design, write or review C#, read [`docs/design-patterns.md`](docs/design-patterns.md). It says
where each kind of change goes: a block, a validation rule, a setting, a failure type, anything that moves
the run or sends text to Reparo.

## Technical debt

[`TECH_DEBT.md`](TECH_DEBT.md) lists the shortcuts and deferred fixes in this repo's own code, tests and docs. Before
you design, write or review a change, read its section for the area you touch. A shortcut gets its entry in the commit
that takes it, and the commit that pays it off deletes it. A gap goes elsewhere: a limit that UiPath, the robot
contract or the spec sets goes in the guide, and work not done yet gets a ticket.

## Code standards: comments

A review enforces these rules, in every language in this repo. In the examples, `-` is wrong and `+`
is right.

### Forbidden

**Comments that explain what the code does.** Code explains itself. A comment is debt that has to be
kept in sync.

```diff
-// Skip the Task if it already completed.
-if (done.Contains(id)) return;
+if (completedTasks.Contains(taskId)) return;
```

**Comments on variables, fields, properties or parameters that explain what they are.** The name has
to be enough.

```diff
-/// <summary>How long to wait for a Recovery, in seconds.</summary>
-public int Timeout { get; }
+public TimeSpan RecoveryTimeout { get; }
```

### Function docs

They may say what a function does, never why. They exist only where strictly necessary and
non-trivial, and then they must be excellent.

```diff
-/// <summary>Resumes the run. Needed because a Recovery may end on another screen.</summary>
+/// <summary>
+/// Finds the blocks to enter, outermost first, to resume at <paramref name="target"/>, with the pass
+/// each loop on the way resumes at. Rejects a target this run can't reach.
+/// </summary>
 public Continuation ContinueAt(TaskPass target)
```

### Allowed and encouraged

**Why something is the way it is,** only in these two cases.

**The implementation is counterintuitive, or complex by the nature of the problem** and not because
of how the code was written. If the writing is the cause, rewrite the code.

```diff
-// Inverted because the flag is set before the block is entered.
-if (!notResuming) SkipToTarget();
+if (resuming) SkipToTarget();

+// Reparo accepts a Continuation only to a Task id it finds in the model's text.
+block.SetAttributeValue(IdRef, $"{fileStem}-{idRef}");
```

**The logic handles a case that should never happen.** The comment says why it is handled
(future-proofing, for example).

```diff
-// Should never happen.
+// Reparo asks only for actions the Bridge offers; a newer Reparo might not.
 default: return Refuse(action);
```

### What follows

- The build must not require XML docs on public members.
- Text that Studio shows to authors, such as a property's description, is part of the product and
  isn't a comment.

## Skills

`.agents/reparo-skills` is a submodule of home's generated `skills` branch. `.agents/skills`
holds one link per shared skill (`<name> -> ../reparo-skills/<name>`) and this repo's own skills,
and `.claude/skills` links to it. Edit shared skills only in home; this repo picks them up, links
included, when it merges a bump PR. Add a skill only this repo needs as a folder in
`.agents/skills`; it wins over a shared skill of the same name. Clone with `--recurse-submodules`,
or fill it later with `git submodule update --init`. Without access to home the submodule stays
empty and the links dangle; nothing here depends on them.

## Commits

Commit messages and PR titles are `type(scope)!: what`. The PR-title CI job checks the title with
`scripts/check_pr_title.py`. Types: `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `build`, `ci`,
`chore`, `revert`. `!` marks a breaking change. The summary is imperative and
lowercase, with no final period. The scope is optional; leave it out for a cross-cutting change.
Example: `docs(glossary): add Stop and Kill`.

The scopes below are the whole list; the check reads it from this section.

- `process`: the blocks and the Process definition
- `run`: a run, its Variables, its UI log and Continuations
- `recovery`: failures, the Recovery, its Modalities and the wire
- `model`: the Process model export
- `settings`: the Bridge's settings
- `logging`: the Bridge's log records
- `studio`: designers and validation
- `retrofit`: adding the blocks to existing workflow files
- `examples`: `examples/`
- `guides`: `README.md`, `docs/guides/`
- `glossary`: `GLOSSARY.md`
- `adr`: `docs/adr/`
- `agents`: `AGENTS.md`, `CLAUDE.md`
- `skills`: the skills submodule, the links to it and this repo's own skills
- `ci`: `.github/`, `scripts/`
- `deps`: dependency bumps
