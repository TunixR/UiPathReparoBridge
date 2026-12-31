# Reparo UiPath Bridge

The UiPath Bridge for [Reparo](https://reparo.tunixr.com): a package of UiPath activities for Studio.
You mark up a workflow file with the Bridge's blocks, and the UiPath activities inside stay as they
are. When the application's UI doesn't behave as expected and nothing in the workflow file resolves
it, the Bridge hands the failure to Reparo. Reparo repairs the screen, and the same run goes on from
there.

**In development: there is nothing to install yet.** For Playwright, see the
[Playwright Bridge](https://github.com/TunixR/PlaywrightReparoBridge).

## What it will need

- A Windows project on .NET 10, with XAML workflow files, in Studio and UiPath Robot 26.10 or later
- One monitor on the machine that runs it
- A Reparo server that speaks robot contract version 4

## Guide

- [Install and settings](docs/guides/install-and-settings.md): how to install the package, the Reparo tab, the
  environment variables that override it, and the Robot key
- [Building a process](docs/guides/building-a-process.md): the blocks, how they nest, other workflow files, what
  to name the blocks, the case id, Recovery tasks, and what Reparo reads
- [Retrofitting an existing workflow](docs/guides/retrofitting.md): the button in Studio and the command
  that add the blocks to the workflow files you have, and what their report leaves to you
- [REFramework](docs/guides/reframework.md): the blocks in `Process.xaml`, its retries beside Reparo's repair, the case id
  and the transaction fields
- [Applications](docs/guides/applications.md): where a Use Application/Browser card goes, and when the application
  stays open after a repair
- [Failures](docs/guides/failures.md): which failures reach Reparo, what acts first, and how to keep one from it
- [Secrets](docs/guides/secrets.md): how to type a password Reparo never gets, and what leaves the machine
- [The Robot machine](docs/guides/robot-machine.md): the session, elevated applications, typing, and what Reparo
  sees
- [Orchestrator and logs](docs/guides/orchestrator-and-logs.md): Stop and Kill during a Recovery, what a job's logs
  show, and the levels to run at
- [Messages](docs/guides/messages.md): what each code in Studio means, why Reparo never saw a failure, and the
  Bridge's warnings and errors

## Development

[`AGENTS.md`](AGENTS.md) holds the conventions, for people too. UiPath's terms and the Bridge's are in
[`GLOSSARY.md`](GLOSSARY.md).
