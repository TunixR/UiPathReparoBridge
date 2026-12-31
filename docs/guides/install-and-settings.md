# Install and settings

## Install

There is no release yet. Once there is, each
[GitHub Release](https://github.com/TunixR/UiPathReparoBridge/releases) has the package to download:
`Reparo.UiPathBridge.Activities.<version>.nupkg`.

### In Studio

1. In Project Settings, set Minimum Robot version to 26.10: the Bridge needs a Windows project on .NET 10.
2. Put the file in a folder, such as `C:\Reparo`.
3. Open Manage Packages, choose Settings, and add the folder as a user-defined package source.
4. Choose that source in the list, and install `Reparo.UiPathBridge.Activities`.

The UiPath Robot that runs the published package must get the Bridge too, in one of the two ways below.

### For Orchestrator jobs

A UiPath Robot connected to Orchestrator doesn't read the package sources you added in Studio. Ask an Orchestrator
administrator to upload the file on the tenant's Libraries page. An on-premises Orchestrator may keep libraries in
the host's feed instead.

No Orchestrator job has installed the Bridge this way yet, so this is unverified.

### For a UiPath Robot without Orchestrator

1. Put the file in a folder on the Robot machine.
2. Add the folder to `packageSources` in the UiPath Robot's `NuGet.config`:

   ```xml
   <add key="Reparo" value="C:\Reparo" />
   ```

   In user mode, that is `%AppData%\NuGet\NuGet.config`. In service mode, it is the one in UiPath's install folder.
3. Restart the UiPath Robot.

UiPath Robot 26.10 in user mode installed the Bridge this way, to run a package file. That UiPath Robot was connected
to Orchestrator, so one without Orchestrator is still unverified, and so is service mode.

## Settings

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
| Silence timeout (seconds) | `REPARO_SILENCE_TIMEOUT` | `120` | How long Reparo's server may give no sign of life during a Recovery before the run gives it up. A Reparo that takes long to decide still gives one: to limit that, set the Recovery deadline |
| Recovery deadline (seconds) | `REPARO_RECOVERY_DEADLINE` | blank: no deadline | The longest a Recovery may take |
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

## A bad setting

A setting that is missing or can't be used doesn't stop the run. The run goes on, and the blocks act as plain
containers: no failure goes to Reparo, and every exception reaches your own handlers. The log has one Error, at
the start of the run, that names the setting without showing its value:

```
[Reparo.run] No failure will go to Reparo: the Reparo tab's Type method must be one of keys, unicode, paste
[Reparo.run] No failure will go to Reparo: REPARO_BASE_URL must be an http:// or https:// URL
[Reparo.run] No failure will go to Reparo: the Credential asset named for the Robot key can't be read: Get Credential failed (Exception)
```
