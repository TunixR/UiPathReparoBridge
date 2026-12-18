# Settings

The Bridge needs to know where Reparo is and which Robot key to send it. You set that once per project, in the
Reparo tab of Studio's Project Settings. Whoever sets up a Robot machine can override any value there with an
environment variable.

## The Reparo tab

Open Project Settings in Studio and choose **Reparo**. Each field has two values:

- **Run** applies when you Run a file in Studio, and in the published package.
- **Debug** applies when you Debug a file in Studio.

So you can point your Debug runs at a test server and keep the Run value for production. The tab marks a value it
can't use in red as you type it, and won't save until you fix it.

| Field | Environment variable | Default | Value |
| --- | --- | --- | --- |
| Base URL | `REPARO_BASE_URL` | none: required | Reparo's address, an `http://` or `https://` URL |
| Connect attempts | `REPARO_CONNECT_ATTEMPTS` | `3` | How many times a run tries to reach Reparo before it gives up the Recovery |
| Silence timeout (seconds) | `REPARO_SILENCE_TIMEOUT` | `120` | How long Reparo may stay silent during a Recovery before the run gives it up |
| Recovery deadline (seconds) | `REPARO_RECOVERY_DEADLINE` | blank: no deadline | The longest a Recovery may take |
| Eval agent id | `REPARO_EVAL_AGENT_ID` | blank: Recoveries | A GUI agent's id in Reparo, a UUID. Only to judge that agent. See [Eval mode](#eval-mode) |
| Credential asset | `REPARO_ROBOT_KEY_ASSET` | blank | The Credential asset that holds the Robot key. See [The Robot key](#the-robot-key) |
| Asset folder | `REPARO_ROBOT_KEY_ASSET_FOLDER` | blank: the job's folder | The Credential asset's Orchestrator folder, such as `Shared/Finance` |
| Process model format | `REPARO_MODEL_FORMAT` | `xaml` | `xaml`, `bpmn` or `compact`. See [What Reparo reads of your workflow file](building-a-process.md#what-reparo-reads-of-your-workflow-file) |
| Type method | `REPARO_TYPE_METHOD` | `keys` | `keys`, `unicode` or `paste`. See [Typing](robot-machine.md#typing) |

Numbers are whole numbers, at least 1.

## Environment variables

A `REPARO_*` variable on the Robot machine overrides the tab's value, for every project that runs there. An empty
variable counts as unset. Use one when machines differ, such as `REPARO_BASE_URL` for a Robot machine that reaches
Reparo through another address.

The Bridge reads the variables at the start of each run: first the Robot process's own, then the User's, then the
Machine's. So a variable you set while the UiPath Robot runs applies from the next run on, with no restart.

## The Robot key

Reparo knows a Robot by its Robot key. Never write the key in the Reparo tab: the published package carries Project
Settings in plain text. Give the Bridge the key one of two ways:

- **A Credential asset** in Orchestrator, with the Robot key as its password. Name it in the tab's Credential asset
  field. The Bridge reads the asset from the job's folder, or from the Asset folder you set. A run from Studio has
  no job folder, so set the Asset folder for those. The Robot needs permission to read the asset, as for UiPath's
  Get Credential.
- **`REPARO_ROBOT_KEY`** on the Robot machine, when no Credential asset is named.

When a Credential asset is named but the Bridge can't read it, it doesn't fall back to `REPARO_ROBOT_KEY`: that's a
bad setting. The Bridge holds the key only in memory and sends it only to Reparo. It isn't in any argument,
property, UiPath variable or log record.

## Eval mode

Reparo's own evaluation uses eval mode to judge one GUI agent; a production Robot never does. With an eval agent id
set, the run is in eval mode: every Recovery is run by that agent, and Reparo judges how it did. The Recovery acts on
the screen and the run continues just as without it. Leave the field blank everywhere else.

Reparo refuses an agent id it doesn't know, as it refuses a wrong Robot key. The failure then goes to your own
handlers, and the log has an Error:

```
[Reparo.recovery] Reparo rejected the Robot key or the eval agent id (HTTP 403) (case_id=..., ...)
```

A project that targets .NET 6 can't tell a refused key or agent id from a server it can't reach. It tries again, up to
the Connect attempts, and logs a Warning that it could not connect.

## A bad setting

A setting that is missing or can't be used doesn't stop the run. The run goes on, and the blocks act as plain
containers: no failure goes to Reparo, and every exception reaches your own handlers. The log has one Error, at
the start of the run, that names the setting without showing its value:

```
[Reparo.run] No failure will go to Reparo: the Reparo tab's Type method must be one of keys, unicode, paste
[Reparo.run] No failure will go to Reparo: REPARO_BASE_URL must be an http:// or https:// URL
[Reparo.run] No failure will go to Reparo: the Credential asset named for the Robot key can't be read: Get Credential failed (Exception)
```
