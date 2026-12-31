# The Robot machine

During a Recovery, Reparo works the machine the way a person would: it sees the screen, then clicks and types. It
doesn't use UiPath's selectors. That asks a few things of the machine the UiPath Robot runs on.

## The session

From the failure until the run goes on, the Robot's Windows session must be unlocked and connected, and its input
must go to the user's own desktop. A locked screen, a disconnected Remote Desktop session, a UAC prompt and the
Ctrl+Alt+Del screen each end the Recovery. The exception then leaves Reparo Process unchanged, as when Reparo can't
be reached, and the log says why:

```
[Reparo.recovery] the screen is locked or on a secure desktop; ending the Recovery (case_id=..., activity_id=..., task_id=...)
```

So turn off the screen saver's lock and sleep on the Robot machine, and don't lock it while a run may fail.

## Unattended runs

- **A fixed resolution.** Set the Resolution Width, Height and Depth in the Robot's settings in Orchestrator, so
  every run's screen has the same size.
- **Minimised Remote Desktop windows.** When someone minimises a Remote Desktop window to the Robot's session,
  Windows stops drawing that session, so Reparo can't see it. On each machine that connects to the Robot's
  session, add the DWORD value `RemoteDesktop_SuppressWhenMinimized` set to `2` under
  `HKEY_CURRENT_USER\Software\Microsoft\Terminal Server Client`, or under
  `HKEY_LOCAL_MACHINE\Software\Microsoft\Terminal Server Client` for every user.
- **No Picture in Picture Virtual Desktop.** Don't run Processes in Picture in Picture's Virtual Desktop mode.

## Elevated applications

Windows silently drops input to an application that runs as administrator when the sender doesn't. So when Reparo
aims at such an application, the action fails with the reason, and Reparo can try another way:

```
the window at (640, 412) runs elevated (integrity 0x3000, above the UiPath Robot's 0x2000), so Windows would drop the input
```

The same holds for the press that starts or ends a drag: the button never goes down on such a window. To let Reparo
work an elevated application, run the UiPath Robot elevated too, as UiPath's own activities need.

## Typing

The Reparo tab's Type method, or `REPARO_TYPE_METHOD` on the Robot machine, sets how Reparo types text (see
[Settings](install-and-settings.md)):

| Value | What Reparo sends |
| --- | --- |
| `keys` (default) | Real key presses for each character the window's keyboard layout can type, Shift and AltGr included, and Unicode characters for the rest: other scripts, emoji, accents on dead keys |
| `unicode` | Every character as a Unicode character |
| `paste` | The text through the clipboard and Ctrl+V. Then it puts back the text the clipboard held. Anything else on it, such as an image, is lost |

Use `paste` when Reparo types into an application through Citrix or another remote client, or into a field that
uses an input method editor (IME), such as for Chinese or Japanese. Keys Reparo holds down are lifted while it
types, and released when the Recovery ends, however it ends.

The value is `keys`, `unicode` or `paste`, in lowercase. Any other value is a
[bad setting](install-and-settings.md#a-bad-setting): no failure goes to Reparo.

## What Reparo sees

- **The whole monitor**: the one that holds the window in the foreground when the Recovery starts, or the main one if
  no window is. Every window on it shows, other applications and notifications included, and Reparo can click any of
  them. Close what Reparo shouldn't see, and turn notifications off on the Robot machine.
- **The screen once it stops changing.** Each time Reparo asks, the Bridge waits 1 second, then looks every
  250 ms until the screen shows the same twice in a row. A screen that never stops, such as one that plays a video, is
  sent as it is after 5 seconds.
- **One monitor.** Reparo sees only that monitor, and acts only on it, so a window on another monitor is out of its
  reach. On a machine with several, each Recovery logs a Warning that names the one Reparo sees:

  ```
  [Reparo.recovery] Reparo sees only \\.\DISPLAY1, one of this machine's 2 monitors (case_id=..., ...)
  ```

  Keep the application on one monitor. Reparo works at any display scaling, but if the monitor's resolution or
  position changes during a Recovery, its next action fails with "the screen changed since the screenshot".

## Attended runs

Keep your hands off the mouse and keyboard while Reparo repairs the screen. Your clicks and keys mix with Reparo's,
and a window you bring to the front gets the keys Reparo meant for another. The Recovery lasts from the failure
until the run goes on at the Task Reparo names or the exception leaves Reparo Process.
