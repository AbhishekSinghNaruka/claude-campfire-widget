# Claude Campfire

A small Windows 11 desktop widget that shows how much of your Claude 5-hour and weekly limits is left.

![The campfire by day and by night, with made-up numbers](docs/campfire.png)

*The numbers in the picture are made up.*

## How to read it

`5h` is your 5-hour limit and `wk` is your week. Each percentage is what is **left**. Under it is the time until the reset, in hours (`4h`) or days (`6d`).

| What you see | What it means |
|---|---|
| Fire | Its size is the 5-hour limit left |
| Face | The lower of the two limits: happy (over 60% left), relaxed (26 to 60%), worried (1 to 25%), asleep (0%) |
| Logs | The week left, in 7 logs. A part-used log still shows |
| Colours | A number is white, amber at 25% left or less, red at 10% or less. A bright hourglass time means that limit is used up |
| Ring by the clock | The lower of the two limits. It empties as that limit runs out |
| Faded | The numbers are old or a reset is due. Don't treat them as live |

Point at the campfire to see the reset times and the last good check.

## What you need

- Windows 11.
- A paid Claude plan.
- Claude Code 2.1.318 or newer, at `%USERPROFILE%\.local\bin\claude.exe`. The widget looks only there.

## Install

1. Get the files: on GitHub, choose **Code > Download ZIP** and extract it, or clone the repository. Put the folder where it can stay.
2. Open PowerShell in that folder (in File Explorer, right-click an empty place in the folder and choose **Open in Terminal**) and build the widget:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
   ```

3. In File Explorer, open `build\ClaudeCampfire.exe`. Open it from there, not from inside another app, so that its files land in your real user folder.
4. Right-click the campfire, choose **Sign in** and finish in your browser.

**Why sign in again?** The widget gives Claude Code its own profile folder, `.claude-campfire` in your user folder. So it cannot disturb your normal Claude Code, and it needs its own sign-in.

To look around without signing in, run `build\ClaudeCampfire.exe --sample`. It shows made-up numbers. Quit the normal widget first, because only one copy runs at a time.

### Optional extras

- **Start with Windows:** tick it in the menu. It puts one shortcut in your Startup folder.
- **Firewall rule:** blocks the widget's program from connecting out. Run this in the project folder and agree to the administrator question:

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\add-firewall-rule.ps1
  ```

  The rule names the program by its full path. Run the script again if you move the folder.

## The menu

Drag the campfire to move it. Click it to check now. Right-click the campfire or the ring for the menu.

| Choice | What it does |
|---|---|
| Check now | Asks for new numbers, at most once a minute |
| Animation | Turns the movement on or off |
| Scene | Picks the picture around the numbers. **Next scene** goes to the next one. **Change by itself** swaps it every so often; **Scenes that take turns** under it chooses which ones (the list stays open while you tick) |
| Always on top | Keeps the campfire above other windows |
| Start with Windows | Opens the widget when you sign in to Windows |
| Reset position | Puts the campfire back at the top right of the main screen |
| Sign in | Signs the widget's own profile in |
| Quit | Closes the widget |

It checks every 5 minutes when plugged in and every 15 on battery.

## Everyday problems

| Problem | What to do |
|---|---|
| **Sign in** button | Your sign-in ended (it lasts about a month). Press it and finish in the browser |
| "Can't update yet" | Check your connection. If it is fine, Anthropic's server may be busy. The widget tries again by itself, at most 15 minutes apart; hover to see when |
| "Reset due, checking" | A limit's reset time passed. Wait for the next check or click the campfire |
| "Claude Code not found" or "too old" | Install or update Claude Code, then click the campfire |
| "Report changed" | Claude Code's answer has changed. The widget needs an update |
| The campfire is missing | Look for the ring (maybe under the `^` arrow by the clock) and choose **Reset position** in its menu. Only if there is no ring either, open the .exe |
| The ring is missing | Windows may hide it under the `^` arrow by the clock. Drag it out |

## Privacy

- The widget has no code for using the internet, and it never opens or copies your sign-in.
- It never reads your chats, projects or files.
- It saves its settings, the last reading and a small error log in `%USERPROFILE%\ClaudeCampfire`. The log holds times and error types only.
- The one thing it writes elsewhere is the Startup shortcut, if you turn that on.
- No outside packages, no analytics, no self-updating.

**Claude Code does contact Anthropic.** That is where your numbers are. The widget starts Claude Code, which uses its own sign-in and keeps its files in `.claude-campfire`. The widget switches off Claude Code's telemetry, error reporting, auto-updater and feedback command. The firewall rule blocks the widget, not Claude Code.

## Remove everything

1. In the menu, untick **Start with Windows**.
2. In the menu, choose **Quit**.
3. If you added the firewall rule, run this in the project folder:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools\remove-firewall-rule.ps1
   ```

4. Delete the widget's saved data and its Claude Code profile:

   ```powershell
   Remove-Item -LiteralPath "$env:USERPROFILE\ClaudeCampfire" -Recurse -Force
   Remove-Item -LiteralPath "$env:USERPROFILE\.claude-campfire" -Recurse -Force
   ```

   This signs out only the widget. Your normal Claude Code (the `.claude` folder) is not touched.
5. Close PowerShell windows that are open in the project folder. Then delete that folder in File Explorer.

If you skipped step 1, press Win + R, type `shell:startup` and delete **Claude Campfire**.

## Build and test

It needs only what Windows 11 already includes.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File test.ps1
```

The results go into `build/`, which is never committed.

`tools\watch-day.ps1` watches the running widget for a day and shows that it makes no connections; `-Summary` shows the result so far.

More: [what it does](docs/SPEC.md), [the plan](docs/PLAN.md), [ideas](docs/IDEAS.md).

## Not affiliated

This is not made or endorsed by Anthropic. The mascot is inspired by Claude Code's, and belongs to Anthropic.

There is no license. You can read the code, but no permission to reuse it is given.
