# Orchestrator and logs

An operator follows a run in the job's logs in Orchestrator, and can end it with Stop or Kill, during a Recovery too.

## Stop and Kill during a Recovery

**Stop** asks the job to end. Reparo Process notices within a quarter of a second, tells Reparo the job stopped, and
rethrows the original exception, as when Reparo can't help. Your handlers get it, and the job ends Faulted with that
exception unless they handle it. A UI failure after a Stop never reaches Reparo:

```
[Reparo.recovery] Not handed to Reparo: the job is stopping (case_id=..., activity_id=..., task_id=..., loop_iteration=[])
```

A Stop doesn't end the workflow by itself. The job shows Stopping until your workflow ends, so check UiPath's Should
Stop activity where your Process can end early.

**Kill** cancels the workflow. Reparo Process tells Reparo the job was killed, and the job ends Stopped, with no
error. A Kill after Reparo repaired the screen tells Reparo the run failed. The UiPath Robot ends the run a few
seconds after a Kill, so the Bridge tries for 2 seconds at most to tell Reparo how the run ended. On the jobs tried,
Reparo heard within half a second.

The run's outcome line says which one ended it: `stopped` or `killed`.

Stop and Kill were seen on Attended jobs. An Unattended job gets them from Orchestrator the same way, but that wasn't
seen yet.

## What a job's logs show

Every line the Bridge writes starts with a tag that names the part that wrote it, and ends with the ids it concerns:

| Tag | Part |
| --- | --- |
| `[Reparo.run]` | The run: Activities, Events, and how the run ended |
| `[Reparo.recovery]` | A Recovery, from the failure handed to Reparo until the run goes on |
| `[Reparo.report]` | The run's result, reported to Reparo after a Recovery |

Search a job's logs for `[Reparo.` to see only the Bridge's lines, or for `case_id=INV-42` to follow one case.

At the Robot's default level, Information, the logs show:

- each Reparo Activity the run enters;
- a Recovery's milestones: the failure handed to Reparo, the connection to Reparo, and where the run goes on;
- why a failure wasn't handed to Reparo;
- one outcome line per run, at Error unless the run completed;
- whether the run's result reached Reparo;
- warnings, such as Variables Reparo can't carry or a Reparo server that can't be reached.

```
[Reparo.run] Activity 'Approve the request' entered (case_id=INV-42, activity_id=Main-ReparoActivity_1, loop_iteration=[])
[Reparo.recovery] UI failure handed to Reparo (case_id=INV-42, activity_id=Main-ReparoActivity_1, task_id=Main-ReparoTask_2, loop_iteration=[])
[Reparo.recovery] Connected to Reparo (case_id=INV-42, ...)
[Reparo.recovery] Reparo recovered the UI: the run goes on at Task 'Confirm the approval' (case_id=INV-42, ...)
[Reparo.run] The run ended: completed after Recovery 3f2c... (case_id=INV-42)
[Reparo.report] report_result sent for Recovery 3f2c...: success true (case_id=INV-42)
```

At Trace, the logs also show each Event as it starts and ends, with its action, its element and the length of what it
typed. They also show each connection attempt, each screenshot Reparo gets, by size, and each Recovery action, with
the length of what it typed.

The outcome line gives one of these outcomes:

| Outcome | The run |
| --- | --- |
| `completed` | reached its end |
| `local` | failed, and Reparo never got the failure |
| `business_exception` | ended in a business exception |
| `recovery_failed` | failed after Reparo couldn't repair the screen |
| `recovery_unavailable` | failed while Reparo couldn't be reached; `/payload_rejected` and `/timeout` say why |
| `continuation_rejected` | failed because the Bridge couldn't go on where Reparo said |
| `continuation_failed` | failed again after Reparo's Continuation |
| `stopped` | failed after a Stop ended its Recovery |
| `killed` | ended by a Kill |

## The case id

Each line holds the run's case id. By default it's the job's Key, the id Orchestrator shows for the job, so a job's
logs and Reparo's records of it share an id. A file with its own Reparo Process takes the case id of the run
that invokes it. To use your own, such as an invoice number, see
[Case id](building-a-process.md#case-id).

## Levels in production

Run production jobs at Information. Use Trace while you look into a Recovery, and only as long as you need it. The
UiPath Robot reads its level as it starts, so restart it after you change the level.

Avoid Verbose. The Bridge never writes at Verbose, but the UiPath Robot then logs every activity's arguments and
variables. See [UiPath's own logs](secrets.md#uipaths-own-logs).

Orchestrator keeps only a limited number of Trace lines per job, and drops the rest. The Execution logs the Robot
keeps on its machine, in `%LocalAppData%\UiPath\Logs`, have them all.

## What the Bridge never logs

At any level, the Bridge's lines never hold the Robot key, a screenshot, what an Event or Reparo typed, a Variable's
value, what it sends Reparo, or UiPath's exception messages. A Task's element shows as you wrote it in Studio, never as
the selector a run computed. Your own Log Message activities and UiPath's lines are yours: see
[Secrets](secrets.md#uipaths-own-logs).
