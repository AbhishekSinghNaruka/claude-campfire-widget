# Claude Campfire: plan

**Status: approved by the owner on 23 December 2026.** The agent workflow in section 10 was approved the same day. Step 2 is being built.

[SPEC.md](SPEC.md) decides what the widget does and [campfire.html](campfire.html) decides how it looks. This file splits the work into features, and records their status: waiting, building, in review, accepted. "§" means a section of the spec.

## 1. Questions for the owner

Each has a recommended answer. "Yes to all" is enough.

| # | Question | Recommended | Needed before |
|---|---|---|---|
| Q1 | **Start with Windows** has to save one small entry outside the widget's folder. Privacy rule 6 says it writes to one folder only, and the removal list in rule 7 doesn't mention an entry. | Allow one exception: a shortcut in your Startup folder. The menu item adds and removes it, and the removal steps list it. | Agreed 23 Dec 2026. Ask again before building F18 |
| Q2 | The design file doesn't draw the **Sign in button**, the **faded state**, "Reset due, checking" or the two error messages. | Put them in the same dark number plate with the same font, without changing the campfire. You judge them after step 3. | Agreed 23 Dec 2026 |
| Q3 | The spec's message says "**No internet**", but a check can also fail for other reasons, and an empty report doesn't say which. | Say "No internet" only when the report comes back with no limits, as the spec does. For a check that timed out or crashed, say "Can't update. These numbers are from 4:51 PM". | Agreed 23 Dec 2026 |

## 2. Smaller choices already made

Tell the orchestrator if any of these is wrong. They are easy to change.

- **Part percentages.** Claude may report tenths. The number left rounds down, but shows 1% until the limit is really used up, so it never looks better than it is and never says 0% early.
- **Widget folder.** `%USERPROFILE%\ClaudeCampfire`. This avoids the private copies the Claude desktop app keeps for new folders in `%LOCALAPPDATA%` (§14, Traps).
- **After a free reset,** the forecast waits again (1 hour or 24 hours) before it speaks.
- **Message order.** The four situations missing from the bottom-line list come first, because they mean there is no live number: Claude Code missing or too old, report changed, sign-in ended, reset due. This also holds while offline: after a reset time has passed, it says "Reset due, checking", not "No internet" (the owner's choice, 24 December 2026).
- **No 5-hour window.** 100%, a full fire, an hourglass with no time beside it. "Starts with your next message" is added to the hover text.
- **Test 3b's result** is saved in the log as "started a window" or "did not", with no numbers.
- **Taskbar ring** uses Windows Forms' tray icon, which Windows includes.

## 3. Features

There are 23 features in steps 2 to 6. F22 was added on 24 December 2026 and is built in step 3. F23 (less memory) was added on 26 December 2026 and is built in step 6. Step 1 is the repository itself.

Rules for all of them:

- A feature owns its files. Nobody else changes them while it is being built.
- Tests go in the feature's own file, `tests/F##…Tests.cs`. The test program finds them by itself.
- Until F09 adds the program's start (`src/App.cs`), "`build.ps1` passes" means that all of `src` compiles and the only error is the missing `Campfire.Program` (CS1555).
- "Done" always includes: `build.ps1` and `test.ps1` pass, the privacy rules hold, the orchestrator has read the changes, and the result matches the spec and the design. The table lists what comes on top.

### Step 2: rules without a screen

| | F01 Shared parts | F02 Report reader |
|---|---|---|
| Goal | The data and names every feature uses (section 5 below) | Turn Claude Code's report into a reading, or say exactly why not |
| Spec | §4, §6, §14 | §6, §14 report format, §4 last two situations |
| Owns | `src/Core/Contracts.cs` | `src/Core/ReportReader.cs`, `tests/samples/*.jsonl` |
| Needs | Nothing | F01 |
| Tests | Default values; times are kept as UTC | Normal report; `limits` null; `rate_limits` null; no `session` entry; empty `resets_at`; one-model weekly limit; unknown kinds and fields; broken line; changed format; used over 100; sign-in end date |
| Done | Matches section 5 exactly | No made-up report ever produces a guessed number, and text in the report is never read for numbers |

| | F03 Look rules | F04 Forecast |
|---|---|---|
| Goal | Stage, logs, number colours, rounding, hourglass times, ring amount | Work out whether a limit runs out before its reset |
| Spec | §4: what it shows, expressions, ring | §4: forecast rules |
| Owns | `src/Core/LookRules.cs` | `src/Core/Forecast.cs` |
| Needs | F01 | F01 |
| Tests | Every edge: 0, 1, 10, 11, 25, 26, 60, 61, 100; week at 0; each of 7 logs; 59 and 61 minutes; 23 and 25 hours; no reset time | Silent before 1 hour and 24 hours; steady pace; fall of 4 and of 5 points; rounding to 5 minutes and 1 hour; both run out; nothing used; clock changed |
| Done | Agrees with `campfire.html` for every whole percentage | Every example can be checked by hand |

| | F05 Messages and situations |
|---|---|
| Goal | Choose the one message, the hover text and the state (live, faded, sign in, error) |
| Spec | §4: bottom line, times, situations |
| Owns | `src/Core/ScreenRules.cs` |
| Needs | F01, F03, F04 |
| Tests | Every message, and every pair to prove the order; every row of the situations table; 19 and 21 minutes old; reset time passed; 12-hour and 24-hour clocks; Indian time |
| Done | One call turns a check result and the time now into everything the screen needs |

### Step 3: campfire on the desktop, with sample numbers

| | F06 Campfire drawing | F07 Campfire motion |
|---|---|---|
| Goal | Draw the scene from `campfire.html`, standing still | Add its movements |
| Spec | §4, §14 `viewBox` trap | §4: animation, expressions |
| Owns | `src/Ui/CampfireView.cs`, `src/Ui/Mascot.cs` | `src/Ui/CampfireMotion.cs` |
| Needs | F01 | F06 |
| Tests | Pictures of all four stages, week used up and each log count, saved into `build/` and compared side by side with the design | Every movement has the design's timing; stop leaves a sensible still picture; processor use measured for 60 seconds per stage |
| Done | The orchestrator sees no difference at actual size and at 2.45 times | Under 2% of one core. If a stage can't meet it, its motion gets simpler |

| | F08 Desktop window | F09 Sample mode |
|---|---|---|
| Goal | A see-through window that lives on the wallpaper | A hidden test menu that shows every situation, for your approval |
| Spec | §4: hover, Sign in button, fading; §5 | §11, §12 step 3 |
| Owns | `src/Ui/WidgetWindow.cs`, `src/Ui/Native.cs`, `src/app.manifest`, `src/AssemblyInfo.cs` | `src/App.cs`, `src/Ui/SampleMenu.cs` |
| Needs | F01 | F05 to F08 |
| Tests | On screen: covered by windows, visible after Win + D, no focus, not in Alt + Tab, drags over both screens, 100% to 200% scaling, one copy only | Every row in §4 can be reached, using only made-up numbers |
| Done | All of these seen working on this laptop | You can run it with `--sample` and try it on your wallpaper |

| | F22 Forest clearing |
|---|---|
| Goal | The ground and sky from `campfire.html` behind the campfire, by day and by night, standing still |
| Spec | §4: ground and sky |
| Owns | `src/Ui/Forest.cs`; the changes it needs in `src/Ui/CampfireView.cs`, `src/Core/Contracts.cs` (`IsNight`) and `src/Core/ScreenRules.cs`; the F01, F05 and F06 tests and `tests/compare-campfire.ps1` where they change |
| Needs | F05, F06. Built before F07, because F07 measures the cost of motion with the forest there |
| Tests | Night starts at 18:00 and ends at 06:00 local time, in several time zones and in every situation; pictures of all four stages by day and by night compared with the design; everything from F06 still holds; the cost of a redraw |
| Done | The orchestrator sees no difference from the design at actual size and at 2.45 times |

**Stop here.** The owner approves the look before step 4.

### Step 4: real numbers

| | F10 Save folder | F11 Claude Code runner |
|---|---|---|
| Goal | Keep position, look, last reading and a small error log | Start Claude Code exactly as §14 says, and return its report |
| Spec | §7 rule 6 | §6, §7 rules 1, 3 and 4, §14 |
| Owns | `src/Core/Store.cs` | `src/Core/ClaudeRunner.cs`, `tests/FakeClaude/`; the ended sign-in in `src/Core/ReportReader.cs` |
| Needs | F01 | F01, F02 |
| Tests | Save and load; damaged file; missing folder; the log can't hold a number, name or email and stays small | With a stand-in program: exact command, settings removed and added, 30-second stop of only that process, missing program, old version, sign-in command |
| Done | Nothing is written anywhere else | A real check works, and other Claude Code processes are untouched |

| | F12 Check timing | F13 Live numbers |
|---|---|---|
| Goal | Decide when the next check happens | Connect timing, runner, reader, saving and screen |
| Spec | §6: how often; §5: click; §8: the rule if 3b fails | §4 situations, §8 test 3b, §6 |
| Owns | `src/Core/CheckTiming.cs` | `src/LiveNumbers.cs`; takes over `src/App.cs` |
| Needs | F01 | F05, F08 to F12 |
| Tests | 5 and 15 minutes; after reset, wake and unlock; never while locked; waits grow to 15 minutes; one click a minute; "no window, no check" switch | Whole flows with the stand-in program: normal, low, out, reset, no internet, sign-in ended and back again |
| Done | No screen, clock or battery is needed to test it | Shows the same numbers as Claude's meter, and test 3b has a logged answer |

### Step 5: living on Windows

| | F14 Taskbar ring | F15 Position memory |
|---|---|---|
| Goal | A ring icon for the limit with less left | Remember a place for each set of screens |
| Spec | §4: taskbar ring | §5 |
| Owns | `src/Ui/TrayRing.cs` | `src/Core/PositionMemory.cs` |
| Needs | F01, F03 | F01, F10 |
| Tests | Pictures of the ring at 100, 50, 25, 10 and 0; hover text; icons are released | Laptop only; laptop plus monitor on the left with negative positions; monitor removed while the widget is on it; changed scaling; first start |
| Done | Readable at 16 pixels on the dark taskbar | The widget can never end up off screen |

| | F16 Motion pauses | F17 Menu |
|---|---|---|
| Goal | Stop the motion when nobody can see it | The right-click menu, and joining step 5 together |
| Spec | §4: animation | §5: controls |
| Owns | `src/Ui/MotionPauses.cs` | `src/Ui/WidgetMenu.cs`; takes over `src/App.cs` |
| Needs | F07, F08 | F13 to F16 |
| Tests | Covered, part covered, locked, battery saver, Windows animations off, turned off in the menu | All seven items, from the widget and from the ring; Quit leaves nothing running |
| Done | Close to 0% processor when paused | Start with Windows works through F18, which was built first |

The owner approved building F18 and F19 on 24 December 2026. No agent runs the firewall scripts or turns on Start with Windows for real.

| | F18 Start with Windows | F19 Firewall rule |
|---|---|---|
| Goal | Start after you sign in to Windows, if you turn it on | Block the widget's program from the internet |
| Spec | §3, §5, §14 Traps | §7 rule 2 |
| Owns | `src/Core/StartWithWindows.cs` | `tools/add-firewall-rule.ps1`, `tools/remove-firewall-rule.ps1` |
| Needs | F17, Q1 | A built widget |
| Tests | On and off; widget moved to another folder; started from File Explorer; real restart | The rule names only the widget's program; remove leaves nothing behind |
| Done | It is off until you turn it on | You approve the Windows prompt yourself |

### Step 6: the full day

| | F20 Full-day test kit | F21 README and removal |
|---|---|---|
| Goal | Record a day of connections, memory and processor use | Short install and removal steps |
| Spec | §11 | §7 rule 7, §10, §11, §12 step 6 |
| Owns | `tools/watch-day.ps1` | `README.md`, `THIRD_PARTY_NOTICES.md` |
| Needs | F01 to F19 | F01 to F20 |
| Tests | A trial run catches a test program that does connect | Follow the removal steps, then check that nothing is left |
| Done | One full day: no connections from the widget, under 75 MB | Someone new could follow it |

## 4. Order

Features listed "together" share no files and don't need each other. Section 10 says who works on each one. Only one agent at a time may open the widget on the screen.

| Step | Branch | Order | Suggested model |
|---|---|---|---|
| 2 | `step-2-rules` | F01, then F02 + F03 + F04 together, then F05 | Smaller for F01 and F03 |
| 3 | `step-3-campfire` | F06 + F08 together, then F07, then F09. **Stop** | Stronger for F06 to F08 |
| 4 | `step-4-real-numbers` | F10 + F11 + F12 together, then F13 | Smaller for F10 and F12 |
| 5 | `step-5-windows` | F15, F14, F16, F18, then F17, then F19 | Smaller for F14, F15 and F18 |
| 6 | `step-6-full-day` | F20, the full day, F21 | Smaller for both |

Each developer uses its own branch, such as `f02-code` and `f02-tests`, in a worktree under `.worktrees/`. Usage limits are in section 10.

## 5. Shared parts

Agreed names, in the namespace `Campfire`. F01 writes the data types. The feature in brackets writes each function. Times are UTC inside the program and become local only when shown. Every function that needs the time takes it as an input, so tests can choose it.

```csharp
public enum CheckOutcome { Ok, NoLimits, Failed, TimedOut, SignInEnded, ClaudeMissing, ClaudeTooOld, ReportChanged }
public enum Stage { Low, Medium, High, Exhausted }
public enum Tone { White, Amber, Red }
public enum ScreenState { Live, Faded, SignIn, Error }

public sealed class Limit                 // one limit, as reported
{
    public string Name;                   // "5-hour", "Weekly", or a model's name
    public double UsedPercent;
    public DateTime? ResetsAtUtc;         // null: no window is running
}
public sealed class Reading
{
    public DateTime TakenAtUtc;
    public Limit FiveHour;                // null: no 5-hour window in the report
    public Limit Weekly;
    public List<Limit> ModelWeekly = new List<Limit>();   // hover text only
    public DateTime? SignInEndsUtc;
}
public sealed class CheckResult
{
    public CheckOutcome Outcome = CheckOutcome.Failed;
    public Reading Reading;               // null unless Outcome is Ok
}
public sealed class ForecastMemory        // where the average pace starts
{
    public DateTime StartUtc;
    public double UsedAtStart;
    public DateTime? ResetsAtUtc;
    public double LastUsed;
}
public sealed class LimitView
{
    public int Left;
    public Tone Tone;
    public string ResetText = "";         // "4h", "6d" or ""
    public bool ResetBright;
}
public sealed class ScreenModel           // everything the campfire, window and ring draw
{
    public ScreenState State = ScreenState.Error;
    public Stage Stage;
    public int Logs;                      // 0 to 7
    public LimitView FiveHour;
    public LimitView Weekly;
    public string PlateText;              // replaces the numbers when not null
    public bool IsNight;                  // 6 PM to 6 AM on the laptop's clock
    public string Message = "";           // the bottom line
    public string HoverText = "";
    public int RingLeft;
    public Tone RingTone;
}
public sealed class Settings
{
    public Dictionary<string, Point> Places = new Dictionary<string, Point>();   // one for each set of screens
    public bool Animation = true;
    public bool AlwaysOnTop;
    public bool? CheckStartsWindow;            // test 3b: null until settled
}
```

Rules for these types:

- They hold data only: public fields, no logic. The defaults above are part of the agreement, so a forgotten value shows as an error and never as a live number.
- `Point` and `Size` are the WPF ones, from `System.Windows`.
- F01 doesn't write `TimingState` or `ScreenArea`. F12 defines the first in `CheckTiming.cs`, and F15 the second in `PositionMemory.cs`.

| Function | Written in |
|---|---|
| `CheckResult ReportReader.Read(string output, DateTime nowUtc)` | F02 |
| `int LookRules.Left(double usedPercent)`, `Stage StageFor(int fiveHourLeft, int weekLeft)`, `int Logs(int weekLeft)`, `Tone ToneFor(int left)`, `int RingLeft(int fiveHourLeft, int weekLeft)`, `string HoursText(DateTime? resetsAtUtc, DateTime nowUtc)`, `string DaysText(DateTime? resetsAtUtc, DateTime nowUtc)` | F03 |
| `ForecastMemory Forecast.Update(ForecastMemory old, Limit now, DateTime nowUtc, TimeSpan window)`, `DateTime? RunsOutUtc(ForecastMemory memory, Limit now, DateTime nowUtc, TimeSpan window)`, `DateTime Round(DateTime localTime, TimeSpan step)` | F04 |
| `ScreenModel ScreenRules.Build(CheckResult last, Reading lastGood, ForecastMemory five, ForecastMemory week, DateTime nowUtc, TimeZoneInfo zone, CultureInfo culture)` | F05 |
| `CampfireView.Show(ScreenModel model)` | F06 |
| `new CampfireMotion()`, `Start(CampfireView view)`, `Stop()` | F07 |
| `WidgetWindow(FrameworkElement picture, Rect signInArea)`, `Show(ScreenModel model)`; events `Clicked`, `Moved`, `MenuRequested`, `SignInRequested` | F08 |
| `new Store(string folder)`, `Store.DefaultFolder`, `Settings LoadSettings()`, `bool SaveSettings(Settings)`, `LastData LoadLast(DateTime nowUtc)`, `bool SaveLast(LastData)`, `bool LogError(DateTime nowUtc, CheckOutcome outcome)`, `bool LogWindowTest(DateTime nowUtc, bool started)` | F10 |
| `new ClaudeRunner()`, `CheckResult Check()`, `void StartSignIn()`, event `SignInFinished`, `Dispose()` | F11 |
| `DateTime? CheckTiming.Next(TimingState state, DateTime nowUtc)`; null means don't check. `void Record(TimingState, CheckResult, DateTime nowUtc)`, `bool MayAsk(TimingState, DateTime nowUtc)` | F12 |
| `TrayRing.Show(ScreenModel model)` | F14 |
| `Point PositionMemory.Place(Settings settings, IList<ScreenArea> screens, Size widget)` | F15 |
| `bool MotionPauses.ShouldMove` and event `Changed` | F16 |

How F02 to F05 behave where the spec leaves room (their classes are `public static`):

- **F02, which result:** both limits read: `Ok`. `rate_limits` or `limits` null, or `limits` empty: `NoLimits`, or `SignInEnded` if the report also gives a sign-in end date that has passed. No output at all, or the report says `is_error`: `Failed`. Anything else that can't be read, including a list without `weekly_all`: `ReportChanged`. F11 adds the real signal for an ended sign-in once it has seen one.
- **F02, no 5-hour window:** no `session` entry leaves `FiveHour` null, but only when every other entry is `weekly_all` or has `group: "weekly"`. Any other entry could be the 5-hour limit under a new name, and must not look like 100% left, so that is `ReportChanged`. When `session` is there, unknown entries are ignored. An empty or null `resets_at` keeps the limit with `ResetsAtUtc` null. A missing or non-numeric `percent` is `ReportChanged`, never 0.
- **F02, what counts as changed:** a percentage that is missing, negative, not a number or infinite; a `resets_at` that is missing, unreadable, or outside the years 2000 to 2099; the same main limit listed twice; an entry without a `kind`.
- **F02, limits for one model:** shown only on hover, so one that can't be read is left out and the rest still counts. The one exception is a number too large for Windows to hold: the whole line is then skipped.
- **F02, lines and dates:** the last usage line and the last result line win. The sign-in end date may be a time with an offset, or Unix seconds or milliseconds. Anything else is null.
- **F03, numbers:** results stay between 0 and 100. Calculation noise up to 0.000000001 is ignored before rounding down. A value that is not a number throws `ArgumentException`.
- **F03, hourglass text:** "" when there is no reset time or it has already passed.
- **F03, stage (changed 24 Dec 2026):** follows the lower of the two limits. The fire already takes its size from the 5-hour limit alone. Sparks and the marshmallow belong to the mascot's stage, so a worried mascot has neither, also beside a big fire.
- **F04, pace:** the average starts at the reset time minus the window, with 0 used. After an early fall of 5 points or more it starts at that moment, with what was used then. `RunsOutUtc` returns null while it must stay silent (1 hour for the 5-hour limit, 24 hours for the week, counted from that start), when nothing is being used, when the limit is already used up, and when it would last until the reset. `Update` returns new data and doesn't change `old`, which is null on the first check.
- **F04, rounding:** `Round` works on local time, because India is half an hour off UTC and rounding UTC to the hour would show 1:30. The caller converts first.
- **F04, same window:** reset times within 5 minutes of each other are the same window. An early fall of 5 points counts as a free reset even if the reset time moved too. The fall is measured from the latest value. `Update` returns null when no window is running.
- **F04, limits of the forecast:** it speaks from exactly 1 hour or 24 hours. Running out exactly at the reset counts as lasting. `Round` goes to the nearest step, and a tie goes up.
- **F05, screens without numbers:** Claude Code missing or too old, a changed report, an ended sign-in, and a first check that hasn't worked yet. The mascot sleeps, the logs and ring are empty, and old numbers stay hidden.
- **F05, numbers:** a missing 5-hour limit, or one with 0 used and no reset time, means no window is running: 100% left and "Starts with your next message". Any other limit without a reset time shows its own percentage. The hourglass never shows more than 5h or 7d.
- **F05, faded:** when the last good check is over 20 minutes old, or a reset time has passed. The plate then shows "From 4:51 PM" or "Reset due, checking" in place of the percentages, which stay in the hover text. F14 must check `State`, because `RingLeft` keeps its last value.
- **F05, forecast:** counted from `Reading.TakenAtUtc`. The time shown is always after now and before the reset. If rounding makes that impossible, the message gives the percentage left instead.
- **F05, order when both limits apply:** the one with less left is named, and a tie goes to the 5-hour limit.
- **F05, hover text (changed 24 Dec 2026):** while the numbers are live and the last check worked: "5-hour reset 01:10", "Weekly reset Mon 13:30", "Last good check 23:14", with the sign-in reminder first when it applies. Without a 5-hour window: "5-hour starts with your next message". A limit for one model keeps its percentage, because the campfire doesn't show it.

How F06 to F08 share the screen:

- **F07, motion:** `CampfireMotion` is an object with one timer. All parts of a stage move on the same few frames, 4.7 to 6 a second, because one redraw costs 2.5 to 3.1 ms and the limit is 20 ms a second. That gives a stepped look, which the owner judges at the end of step 3. The app calls `Stop` before it closes the window.
- **F09, render mode:** the app sets `RenderOptions.ProcessRenderMode = SoftwareOnly` before it makes a window. Without it the widget uses about 75 MB of private memory, over the limit of 60; with it 50 to 54 MB, at the same processor cost at 100% scaling. At 200% motion then costs 21 to 26 ms a second instead of 16 to 18.
- **Memory** is judged by private memory, which is what the widget itself needs. The working set also counts Windows files shared with other programs, and passes 60 MB (about 61) once the menu has been opened. Task Manager shows 12 to 14 MB.
- **F22, night:** `ScreenRules.Build` sets `ScreenModel.IsNight` in every state, from the local time: true from 18:00 up to 06:00. Only the picture uses it. The hours are on the owner's "revisit later" list in `docs/IDEAS.md`, so they stay in one place in the code.
- **F06 draws everything you see**, always as one picture of 160 × 120 units: scene, plate, numbers, hourglasses, `PlateText`, the Sign in button's look, and the faded look. `CampfireView` is a `FrameworkElement`, and its read-only `SignInArea` says where the button is. It also offers the parts that move, so F07 can move them without redrawing.
- **F08 doesn't know `CampfireView`.** It holds any picture of that size, so both can be built at the same time. It has 4 clear units around the picture for the soft shadow. The widget's position always means the corner of the 160 × 120 picture.
- **F08's `Show`** uses only `State` (is the Sign in area a button?) and `HoverText`. The app gives the same model to the picture and to the window.
- **F08, extras for the app:** `Position`, `Scale`, `AlwaysOnTop`, `MoveToStart()`, `Handle`, and the events `ScreensChanged` (F15) and `Closed`, raised when something other than the app closes the window: the app then quits.
- **Known limit of the ring (F14):** if Explorer is too busy at Windows start, the ring can be missing until Explorer or the widget restarts.
- **Screens (F17):** the widget is placed again at WidgetWindow's own ScreensChanged. That comes half a second after Windows' message, when Windows Forms knows the new screens.
- **Tests on an invisible desktop:** test.ps1 shows nothing on the owner's screen. `-OnScreen` runs the tests on the real one; three tests are skipped otherwise or without two screens. There is no real pointer there, so a fake right-click needs its press and release delivered together.
- **Memory (F17):** 59.5 MB of private memory in one real run with the menu opened three times (limit 60). F20 must watch it.
- **Repair of the Startup shortcut (F18):** a program on a drive that isn't connected counts as gone, so starting a second copy would take over the shortcut.
- **Checks that disturb the owner** (Win + D, moving other windows, changing the scaling or unplugging a screen) are never done by agents. The orchestrator collects them and asks the owner.

How F10 to F13 behave:

- **F10, what is saved:** `settings.json`, `last.json` and `errors.log`, only in the widget folder. `LastData` holds the last good `Reading` and the two `ForecastMemory` values. A damaged file counts as missing, and saving never throws. `LoadLast` returns null for a reading from the future, because a changed clock must not make old numbers look live.
- **F10, the log** takes only a time and an outcome or the answer of test 3b, never free text, so nothing private can get in. It keeps the newest 500 lines at most.
- **F11, no sign-in** (seen on 24 December 2026 with an empty profile): exit code 0, an `assistant` line with `local_command_run.command` = `usage` but no `usage_report`, and a `result` line without `credential_expires_at`. Both missing means `SignInEnded`. Only one missing means `ReportChanged`. A report from a sign-in that ran out by itself has not been seen yet.
- **F12, when test 3b failed:** automatic checks stop while no 5-hour window runs, also after a failed check, but a click still checks. Otherwise the widget could never notice that Claude is in use again.
- **F11, too old:** the version number of the file `claude.exe` is below 2.1.318. It is read without starting the program.
- **F11, its own processes:** each one runs in a Windows job that ends with the widget, so only processes the widget started can be stopped, together with anything they started. Their output is never logged. The sign-in is different: only Claude Code itself is in its job, because the browser it opens belongs to the owner and must never be closed.
- **F11, environment:** `NODE_OPTIONS`, `BUN_OPTIONS` and `NODE_TLS_REJECT_UNAUTHORIZED` are removed too, because they could load foreign code into Claude Code or switch off its certificate checks. The owner's proxy settings stay.

- **F13, test 3b** uses the ordinary checks. Two in a row without a window: a check doesn't start one. A new window that is still at exactly 0 used a few minutes later, twice: it does, because nobody was using Claude. Two later checks without a window overturn a "does". Without a window means within one run of the widget, 2 minutes to 4 hours apart.
- **F13, known limits:** if test 3b says "does", a weekly reset without a window shows "Reset due, checking" until a click, and a new window is noticed after a click. Look at both again if that is the answer. If the clock is set back while offline, an old reading can look live again for up to 20 minutes.
- **Step 4, tested with the real program:** same numbers and reset times as Claude's own report; closes in 0.3 seconds during a check and leaves nothing running; no internet with an old reading, with none, and back; an empty profile shows Sign in. About 1.4% of one processor core and 56 MB. Measure processor cycles, not `TotalProcessorTime`: that counts in 15.6 ms steps and showed up to four times too much, for sample mode too. Not tested: a real sign-in, real sleep and lock, a full day, the answer of test 3b.
- **F13, when a check does start one:** after the window ends, the screen says 100% and "Starts with your next message", and it still fades after 20 minutes, so an old number never looks live.
- **F13, the program:** no arguments starts the live widget, `--sample` the sample one. Until F17 the live menu has only Check now, Sign in and Quit.

A worker who needs a change here asks the orchestrator, who changes this section first.

## 6. Flows

Each is tested from start to finish by the orchestrator once its last feature is accepted.

| Flow | What happens | Features |
|---|---|---|
| A. First start and sign-in | Widget appears top right → first check says there is no sign-in → **Sign in** button → Claude Code opens your browser → you finish there → the next check shows numbers | F01, F02, F05, F06, F08, F10, F11, F12, F13, F15 |
| B. Normal check | Timer → Claude Code starts, asks Anthropic, returns the report and closes → percentages and times are kept, the rest is dropped → campfire, message and ring update → reading saved | F01 to F08, F10 to F14 |
| C. A limit running low | 25% left of either limit: amber number and worried face. A low 5-hour limit also makes the fire small, a low week leaves few logs. 10% left: red | F03 to F07, F14 |
| D. A limit running out | 0%: smoke and embers, sleeping mascot, bright reset time. If the week runs out there are no logs either | F03, F05, F06, F07, F14 |
| E. A reset | Reset time passes → "Reset due, checking" → a check straight away → new numbers. A fall of 5 points earlier than expected restarts the forecast | F02, F04, F05, F11, F12, F13 |
| F. No answer (offline or too many requests) | Report comes back with no limits → old numbers stay, with their time → after 20 minutes it fades → waits grow up to 15 minutes (F34) → recovers by itself | F02, F05, F08, F10, F11, F12, F13 |
| G. The sign-in ending | 3 days before: "Sign in again by Thursday" → ended: still picture and **Sign in** button → as flow A | F02, F05, F07, F08, F11, F13 |
| H. Moving, or unplugging the monitor | Drag → place saved for this set of screens → monitor unplugged → moves to the laptop screen → plugged in → goes back | F08, F10, F15 |
| I. Quitting or removing | Quit stops the widget and only its own Claude Code process. Removing: turn off start with Windows, quit, remove the firewall rule, delete the program, its folder and `.claude-campfire` | F11, F17, F18, F19, F21 |
| J. Claude Code missing, old or changed | One sentence says what is wrong and what to do. No numbers are shown as live | F02, F05, F08, F11 |
| K. Lock, sleep and battery | Locked: no checks and no motion. Waking or unlocking: check straight away. On battery: every 15 minutes. Battery saver: motion stops | F12, F13, F16 |
| L. Test 3b | After a reset, with no Claude in use, the widget checks, waits two minutes and checks again, then logs the answer. If a check starts a window, it stops checking while none is running | F10, F12, F13 |

## 7. Coverage check

| Spec | Covered by |
|---|---|
| §1 goal, §2 decisions | All features; the ring is F14 |
| §3 included | Usage and resets F02, F03. Forecast F04. Look F06, F07. Ring F14. Drag F08, F15. Always on top F08, F17. Start with Windows F18. Sign-in reminder F05 |
| §3 one-model weekly limit | F02, F05 |
| §4 what it shows | F03, F05, F06, F08 |
| §4 ground and sky | F05, F06, F22 |
| §4 expressions | F03, F06, F07 |
| §4 animation | F07, F16, F17 |
| §4 bottom line, situations | F05, F08, F09 |
| §4 forecast | F04 |
| §4 taskbar ring | F14 |
| §5 position and controls | F08, F12 (click), F15, F17 |
| §6 the call | F02, F11 |
| §6 how often | F12, F13 |
| §7 rule 1, no internet code | `test.ps1` scan, every review, F20 |
| §7 rule 2, firewall | F19 |
| §7 rules 3 and 4 | F11, every review |
| §7 rule 5 | `build.ps1` uses only Windows parts |
| §7 rule 6, one folder | F10; see Q1 |
| §7 rule 7, removal | F18, F19, F21 |
| §8 test 3b | F12, F13, flow L |
| §9 sign-in about monthly, format changes | F05, F02 |
| §10 borrowed code | F21; checked in every review |
| §11 finished | F09 (situations), F20 (day, memory), F21 (removal), flows F, H and K |
| §14 traps | F06, F08, F10, F11, F18 |

**Left out on purpose** (§3): phone version, history charts, sound or pop-up alerts, usage credits, light theme, several accounts, automatic updates.

**Public repository:** the owner chose public on 23 December 2026, after being told that §4 says sharing the mascot needs Anthropic's permission. The spec's real usage numbers were replaced with made-up ones before publishing.

## 8. Risks

| Risk | What we do |
|---|---|
| We have not seen the report with no 5-hour window, or with the sign-in ended | F02 accepts what the spec describes. F11 tries an empty profile to see the second one. Made-up samples are replaced only by cleaned ones |
| Staying visible after Win + D while other windows can cover it has no official Windows setting | F08 proves this first, before the rest of the window |
| See-through windows are drawn by the processor, which may break the 2% target | F07 measures early and lowers the frame rate or simplifies the motion |
| A program of this kind can use close to 60 MB | Measured in F09 already, not left until step 6 |
| Building uses the same Claude limits the widget shows | Usage check before every group of agents, one team from 80%, stop at 90% |

## 9. Status

| Step | Status |
|---|---|
| 1. Project setup | Accepted, in `main` |
| 2. Rules without a screen: F01 to F05 | Accepted by the owner on 24 December 2026, into `main` through a pull request |
| 3. Campfire with sample numbers: F06 to F09, F22 | Accepted by the owner on 24 December 2026, into `main` through a pull request. The owner did not report on each try, so still to confirm by eye: Win + D, two screens, scaling, Explorer restart, the menu closing on a click elsewhere |
| 4. Real numbers: F10 to F13 | In `main` since 24 Dec 2026, pull request 3 |
| 5. Living on Windows: F14 to F19 | Accepted by the owner on 25 December 2026, into `main` through pull request 4. The owner added the firewall rule and turned on Start with Windows |
| 6. Full day and README: F20, F21 | Built, reviewed, merged; 625 tests pass. Full-day watch, 25 December 2026, 12.7 hours: 0 connections (pass), memory up to 60.4 MB (fail, limit 60). F23 fixed two causes and is merged, 626 tests pass: Windows' memory pools kept unused room, and opening the menu loaded typing services. In a hard test (600 checks, menu opened 10 to 30 times) 60.8 MB became 57.6. The watch runs again with the new version, in `build\watch-day-2` On 26 December at 18:13 it jumped to 67.9 MB, when the owner changed the display from "second screen only" to "extend" and Windows loaded both graphics drivers into the widget; a fresh copy then starts at 63.8 MB. Fail again. F33 looked for a way out and found none: an empty WPF window already needs 62 MB with both drivers loaded. The owner raised the limit from 60 to 75 MB on 28 December 2026. That day the server answered "too many requests" and the widget stayed on "Reset due, checking" for up to an hour; F34 fixed the texts and the waits, merged. The watch ran again with the version that also has step 7, on 28 and 29 December 2026: 8.0 hours in two parts, 0 connections (pass), memory up to 70.1 MB (pass, limit 75). Mostly at rest overnight. Not seen yet: a sleep of the laptop, and the removal steps done for real. Accepted by the owner on 29 December 2026, into `main` through pull request 5 |
| 7. Choose or cycle scenes: F24 to F32 | Approved by the owner on 26 December 2026, section 11. Building on `step-7-scenes`, which starts from step 6. It goes into `main` after step 6. F24 merged (2,304 pictures identical before and after, 630 tests pass). F25 and F26 merged, 637 tests pass; still to try by hand: the Other window, the submenus and a change after real sleep. F27 merged, 644 tests pass. F28 and F29 merged, 660 tests pass, processor use about the same as the campfire. F31 merged, 668 tests pass. F32 merged, 677 tests pass, its processor time is below the campfire's. The owner confirmed the napping babies; F30 merged. Tried in a hidden separate copy with a stand-in for Claude Code: every scene shows, changes by itself, 63 to 64 MB with both graphics drivers. Processor while moving: 1.1 to 1.9% of one core; the dinosaurs used 2.4% and now draw four times a second instead of five, 1.9%. The owner tried the scenes and asked for ticks, F35, merged, 700 tests pass. 8.0 hours with a change every hour: at most 70.1 MB (pass). Accepted by the owner on 29 December 2026, into `main` through a pull request. Not tried yet: a change after real sleep |

## 10. Agent workflow

The owner's limits, set on 23 December 2026: up to 10 agents at once across all roles, and work stops at 90% of either usage limit. These replace the earlier limits of two agents and 80%. Only until the weekly reset on 28 December 2026, the owner raised the weekly stop, first to 96% and on 26 December to 100%; the 5-hour stop stays at 90%.

### Who does what

| Role | How many | What it does | What it can't do |
|---|---|---|---|
| Main orchestrator (the local thread) | 1 | Starts every agent, checks usage, reads every change, runs the tests, has the final say, merges | Write feature code |
| Feature lead | 1 for each feature | Turns the plan into two exact briefs, then judges the reviewers' findings and gives a verdict | Write code, start agents, merge |
| Code developer | 1 for each feature | Writes the feature's files in `src/` | Touch the tests or any other file, start agents, merge |
| Test developer | 1 for each feature | Writes the feature's tests and made-up samples from the spec and section 5, without seeing the code | Touch `src/`, start agents, merge |
| Reviewer | 2 for each feature, 3 for F08, F10, F11, F13, F18 and F19 | One checks correctness, spec and design. One checks privacy. The third checks Windows behaviour. Each starts fresh and tries to prove the work wrong | Change files |

Splitting code from tests lets two developers work on one feature without sharing a file. It also means the tests check the spec, not the code.

**Leads don't start agents.** The rule that workers don't start their own agents still stands. The lead writes the briefs and the main orchestrator starts the agents, so one place counts them, checks usage and can stop everything.

### One feature, from start to finish

1. **Brief.** Usage check, then the lead writes a brief for each developer: goal, spec sections, files, shared parts, tests, what done means, privacy rules.
2. **Build.** The two developers work side by side, each in its own branch and worktree. The orchestrator joins both and runs the tests.
3. **Review.** The reviewers read the changes and run the tests. Each problem needs the file, the line and a way to make it happen.
4. **Fix.** The lead drops false alarms and sends the rest back to the same developers. After two failed rounds, stop and ask the owner.
5. **Final say.** The orchestrator reads the changes, runs the tests, compares with the spec, design and privacy rules, then accepts or refuses. Nobody else's "looks good" is proof.
6. **Owner's yes.** After the whole step, the orchestrator tests the complete flows and shows the result. The step goes into `main` only after the owner says yes, and always through a GitHub pull request (the owner's rule from 24 December 2026).

### Limits

- Section 4 lists the features that run together: at most three teams, and at most 8 agents working at once.
- Usage is checked before every group of agents. From 80%, only one team runs at a time, so that running agents don't carry usage past 90%. At 90%, nothing new starts, the current review is finished, and the state is saved here.
- Only one agent at a time may open the widget on the screen.
- The whole plan is 111 agent runs before any fixes: 21 leads, 42 developers and 48 reviewers. Nobody knows yet what one team costs, so usage is recorded before and after F01 and reported to the owner.

## 11. Choose or cycle scenes (step 7)

**Approved by the owner on 26 December 2026.** The menu's ease of use is to be looked at again (IDEAS.md, R4). It is built on its own branch while step 6 is still being tested, and goes into `main` after step 6. Asked for on 26 December 2026. A scene is one animated picture around the numbers; today there is one, the forest campfire. Which others go in is picked in a separate thread, so this works with any list.

### What the owner sees

The right-click menu gets one new line, **Scene**, with a submenu:

- one line for each scene, with a dot at the one showing now; choosing one shows it at once
- **Next scene**
- **Change by itself:** Off (the start value), every hour, every 6 hours, every day, every week, or **Other**, a small window for a whole number of hours (1 to 720) or days (1 to 30). Under it, **Scenes that take turns**: a tick for each scene, in a list that stays open while ticking (asked for on 28 December 2026)

### Rules

1. **Every scene tells the same story.** It shows the four moods, the weekly amount in 0 to 7 steps, day and night, faded and signed out. The numbers, their colours, the hover text and the ring never change with the scene.
2. Cycling goes through the ticked scenes in the menu's order, then starts again. All are ticked at first, and the last one stays ticked. "Next scene" follows the ticks too; any scene can still be picked by hand. Ticking does not restart the time.
3. The time is counted by the clock, also while the laptop sleeps or is off. If the time passed meanwhile, the scene moves on by one, never by several.
4. Choosing a scene by hand starts the time again. Cycling stays on.
5. If the clock was set back, the time starts again from now.
6. Animation off still means no motion. The scene can still change, as a still picture.
7. Only the scene on show is kept in memory. The limits stay: under 75 MB, at most 2% of one core while moving.
8. The settings file gets four more values: the scene, the hours between changes, the time of the last change, and the scenes left out of cycling (so a scene added later takes part). An unknown scene name falls back to the forest campfire. No usage numbers, no internet.

### Features

| # | Feature | Files | Needs |
|---|---|---|---|
| F24 | Scene list: the forest campfire becomes the first scene behind one shared contract, looking exactly as now | `src/Core/Contracts.cs`, `src/Ui/Scenes.cs`, `CampfireView.cs`, `CampfireMotion.cs` | F23 merged |
| F25 | When to change: rules 2 to 5 without a screen, and the stored values | `src/Core/SceneTimer.cs`, `Store.cs` | F24 |
| F26 | Menu, the Other window, joined up in the app | `src/Ui/WidgetMenu.cs`, `src/Ui/SceneInterval.cs`, `src/App.cs` | F24, F25 |
| F35 | Ticks for the scenes that take turns (merged) | `SceneTimer.cs`, `Contracts.cs`, `Store.cs`, `WidgetMenu.cs`, `App.cs` | F25, F26 |
| F27 on | One feature for each picked scene | one new file each | F24, the owner's picks |

Done means: the forest campfire's pictures are the same as before, every scene passes the same picture tests in every situation, cycling is tested with a made-up clock, and a watch of at least 8 hours with cycling every hour stays under 75 MB.

### Picked scenes (26 December 2026)

The designs are in `docs/animations/animations.html` on the local branch `animation-looks` (7dddd3d), not merged yet. In the menu's order:

| # | Scene (number on the demo page) | Notes |
|---|---|---|
| F24 | Forest campfire (1) | Already built, stays first |
| F27 | Hot cocoa (5) | |
| F28 | Snowman (6) | |
| F29 | Rocket (7) | |
| F30 | Dinosaur family (16) | All seven babies are always drawn: the awake ones show the week left, the others nap. The napping still needs the owner's yes. It has about twice the moving parts of the campfire, so measure memory and processor first |
| F31 | Tiny planet (19) | |
| F32 | Handheld game (23) | It fills the widget like a box, which section 4 of the spec rules out. The owner picked it knowing this, so the spec gets this one exception |

Before building: draw the faded and signed-out states of the new scenes (missing in the designs), remove the drawing code of the rejected scenes, and update the spec.
