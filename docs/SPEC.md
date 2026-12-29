# Claude Campfire: specification

Version 1.1, 22 December 2026. The design is final and the first test has passed, with one part left to check. No code is written yet.

"You" means the owner of the laptop. This file decides **what the widget does**. [campfire.html](campfire.html) decides **how it looks and moves**: open it in a browser and drag the sliders. If the two disagree, this file wins. Section 14 has the technical details for whoever builds it.

## 1. Goal

See your Claude 5-hour and weekly usage on your Windows laptop without opening Claude, with nothing sent to anyone except Anthropic.

**It works if** you can tell in two seconds how much is left, when it resets, and when it is running low.

## 2. Main decisions

| Decision | Choice | Why |
|---|---|---|
| Where the numbers come from | The widget asks Claude Code, Anthropic's own program, already on the laptop | The widget never needs your sign-in or the internet |
| Where it sits | On the wallpaper, with a small ring icon in the taskbar, next to the clock | The wallpaper is what you asked for. The ring covers the times when windows hide it |
| Look | Campfire, with a mascot that has four expressions | You found the meter dull and wanted something compact and creative |
| One object or two | One object shows both limits | Two separate gauges aren't needed. Both limits still show, because either one can stop you |
| Our code or theirs | Our own, borrowing ideas and small pieces from four MIT-licensed projects | You can trust it because it is small and has no outside parts |

## 3. First version

**Included:** 5-hour and weekly usage, reset times, run-out forecast, one animated look, taskbar ring, drag to move, always-on-top option, start with Windows, sign-in reminder.

**Left out for now:** phone version, usage history charts, sound or pop-up alerts, usage credits, light theme, several accounts, automatic updates.

A weekly limit for a single model appears in the hover text only if Claude Code reports one. Your account shows none today.

## 4. What it shows

The widget is one small object with no box around it, floating on the wallpaper. It is 160 × 120 pixels at 100% scaling.

- **Always visible:** the campfire, both percentages and both reset times.
- **Reset times:** on a second line under each percentage, with an hourglass icon: hours for the 5-hour limit (4h), days for the week (6d). They round up, so 1h means the last hour and 1d the last day. The icon and time turn bright white when that limit is used up.
- **Fire size:** the 5-hour limit left.
- **Logs:** the week left, in 7 logs. Each is one seventh of the limit, and a part-used log still shows.
- **Ground and sky:** the campfire stands in a small forest clearing: grass, earth, stones, a mushroom and pine trees. By day there is a cloud. At night there are stars, a moon and warm firelight on the ground, which shrinks with the fire. Night is 6 PM to 6 AM on your laptop's clock. The wallpaper still shows all around it, and nothing in the ground or sky moves or means anything. (Chosen 24 December 2026.)
- **On hover:** three short lines: "5-hour reset 01:10", "Weekly reset Mon 13:30" and "Last good check 23:14". The percentages and the run-out forecast are left out, because the owner found them confusing there. Problems come first, as described under "The bottom line".
- **Percentage:** what is **left**, because these objects run down as you use Claude. Claude's own meter shows what is used, so 16% there is 84% here.
- **Number colour:** white, amber at 25% left, red at 10% left. The object changes too, so colour is never the only clue.
- **Times:** your Windows time zone and clock format. Under 24 hours away shows the time; further away adds the day.
- **Taskbar ring:** whichever limit has less left. The ring empties as that limit runs out and uses the same white, amber and red. Hovering shows both limits. Windows may tuck the icon under the ^ arrow until you drag it out.

### The mascot's four expressions

| Stage | Left of the lower limit | Face and body | Movement |
|---|---|---|---|
| Low use | More than 60% | Sparkling eyes, pink cheeks, open smile, golden marshmallow | Hops |
| Medium use | 26 to 60% | Relaxed eyes, small smile, fresh marshmallow | Breathes slowly |
| High use | 1 to 25% | Wide eyes, raised brows, wobbly mouth, sweat, hands to the fire | Shivers |
| Exhausted | 0% | Slumped, drooping eyes, faded colour, sleep bubble | Snores; the fire is smoke and embers |

The face follows whichever limit has less left, so a nearly used week never hides behind a smile (owner, 24 Dec 2026). The fire's size follows only the 5-hour limit, and the logs only the week, so a worried mascot can sit beside a big fire.

If the week runs out first, there are no logs, the fire goes out and the mascot is exhausted, because Claude stops in that case too.

### Animation

- It shows meaning: lively when there is plenty, slow when low, asleep or still at zero.
- It pauses when windows cover the widget, when the screen is locked and on battery saver.
- It can be turned off, and it is off if Windows animations are off.
- Target: under 2% of one processor core while moving. A look that can't meet this gets simpler motion.

### Scenes

The forest campfire described above is the first of seven scenes (chosen by the owner, 26 December 2026). The others are hot cocoa, a snowman, a rocket, a dinosaur family, a tiny planet and a handheld game.

- **Every scene tells the same story:** the four moods, the 5-hour limit in one object, the week in seven objects or steps, day and night, faded and signed out. The numbers, their colours, the hover text and the taskbar ring are the same in all of them.
- **Dinosaur family:** all seven babies are always there. The awake ones show the week left and the others nap (owner, 28 December 2026).
- **Handheld game:** its console fills the widget, the one exception to "no box around it".
- **Menu:** under **Scene**, pick one, go to the next one, or let it change by itself every hour, 6 hours, day, week or another time. **Scenes that take turns** has a tick for each scene, and only ticked ones take turns. At least one stays ticked.
- Only the scene on show is kept in memory, and each stays within the limits for memory and processor.

### Using the mascot

The mascot is a small blocky orange character drawn for this widget and inspired by Claude Code's mascot. That is fine for a widget only you use. Sharing the widget with others would need Anthropic's permission or a different character.

### The bottom line

While all is well, the hover text has only the three lines above, and messages 2, 3, 4 and 6 are worked out but not shown (owner, 24 Dec 2026). A problem (1), "Reset due, checking" and the sign-in reminder (5) show as a first line. After a failed check the last line is "Next try at 5:03 PM", if a check is planned (not while paused). When the numbers on the campfire are faded, the hover text still gives the percentages.

Only one message applies at a time. The first that applies wins:

1. Can't update: "Can't update yet. These numbers are from 4:51 PM". With no numbers yet: "Can't update yet"
2. Limit reached: "5-hour limit reached. Weekly still has 55% left"
3. Forecast to run out before the reset: "Weekly may run out Fri, about 1 AM"
4. At 25% left or less: "5-hour has 18% left"
5. Sign-in ends within 3 days: "Sign in again by Thursday"
6. Otherwise: "On track until both resets"

If the sign-in has ended, the object goes still and a small **Sign in** button appears in place of the numbers. If the widget can't update, the object fades and shows the time of its last numbers.

### Forecast rules

- It uses your average pace since the window began.
- It stays silent until 1 hour of the 5-hour window, or 24 hours of the week, has passed. Early forecasts jump around too much.
- If usage falls by 5 points or more before the reset time, you probably used a free reset. The forecast starts again from that moment.
- Times are rounded to 5 minutes for the 5-hour limit and to 1 hour for the week.
- If both limits would run out, it names the one that runs out first.

### Situations

| Situation | What you see |
|---|---|
| No 5-hour window running | 100% left and no reset time. Hover says "5-hour starts with your next message" |
| Limit reached | Mascot exhausted, 0%, and that limit's reset time turns bright |
| Last good check over 20 minutes old | Object fades and shows the time of the numbers |
| A reset time passes before a new check | "Reset due, checking". It never assumes 0% |
| A check ends after the reset time and fails | "Can't update yet". It still never assumes 0% |
| A check fails: offline, "too many requests" or anything else | "Can't update yet". It never claims "No internet", because it can't tell |
| Claude Code missing or too old | One sentence saying so, and what to do |
| The report has changed format | "Claude Code's report changed. The widget needs an update." No guessed numbers |

## 5. Position and controls

- It starts at the top right of the main screen (the one Windows calls the main display), 24 pixels from the edges. Drag it anywhere on either screen.
- It remembers its place separately for "laptop only" and "laptop plus monitor". If a screen is unplugged, it moves to one that is still on.
- Normal windows cover it. It must stay visible when you press Win + D.
- It never takes keyboard focus and doesn't appear in Alt + Tab.
- Clicking it checks now, at most once a minute.
- Right-clicking the widget or the ring opens the menu: Check now, Scene, Animation on or off, Always on top, Start with Windows, Reset position, Sign in, Quit.

## 6. How it gets the numbers

1. The widget starts Claude Code in the background and asks for its usage report.
2. Claude Code uses its own sign-in to ask Anthropic.
3. Claude Code returns the report as data and closes.
4. The widget keeps the percentages and reset times and discards the rest.

**Requirements for that call**

- Use the original, unmodified Claude Code.
- Turn off tools, plugins, connected apps and saved sessions. Set a spending cap of 1 cent as a safety net.
- Turn off Claude Code's optional traffic with the four separate settings: `DISABLE_TELEMETRY`, `DISABLE_ERROR_REPORTING`, `DISABLE_AUTOUPDATER` and `DISABLE_FEEDBACK_COMMAND`. Without them, Claude Code also contacts Datadog, an outside logging company.
- Don't use the all-in-one setting, `CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC`. It also stops Claude Code from fetching the limits.
- Use only the limits in the data report. Never read numbers from the report's text: with no internet, the text shows the last saved numbers without saying they are old.
- Treat an empty limits list as "can't update", even though Claude Code reports success.
- Get the sign-in end date from `credential_expires_at` in the same report, never from the sign-in file.
- Give the widget its own Claude Code profile folder, `.claude-campfire` in your user folder, so it can't disturb your normal Claude setup.
- Never send a chat message to find out usage. That would use your limit and could start your 5-hour clock.
- Stop a check that takes over 30 seconds, and only that check.

**How often**

| When | Check |
|---|---|
| Laptop in use, plugged in | Every 5 minutes |
| On battery | Every 15 minutes |
| Just after a reset, waking or unlocking | Straight away |
| Locked or asleep | Never |
| After a failure | Wait longer each time, up to 15 minutes, plugged in or on battery |

Claude Code reuses a reading for 60 seconds, so checking more often than once a minute gains nothing.

## 7. Privacy rules

These are pass or fail. If a feature needs one of them broken, the feature goes.

1. The widget has no code for using the internet.
2. A Windows Firewall rule also blocks the widget's program. Adding it needs your administrator approval once.
3. The widget never opens, copies or stores your Claude sign-in.
4. The widget never reads your chats, projects or files.
5. No outside packages, no analytics and no self-updating. It is built only with what Windows already includes.
6. It writes to one folder only: position, look, the last reading and a small error log. The log holds times and error types, with no usage numbers or account details.
7. Quitting and deleting that folder, the `.claude-campfire` profile, the program and the firewall rule removes everything.

**What this can't promise:** Claude Code itself still contacts Anthropic, because that is where the numbers are. "Nothing leaves the laptop at all" and "live usage" can't both be true. The promise is that nobody new receives anything.

## 8. The first test: passed, one part left

Run on 22 December 2026 with Claude Code 2.1.355, after you signed in to the widget's own profile.

| Pass mark | Result |
|---|---|
| 1. The report has both limits, with percentages and reset times | **Pass** |
| 2. The numbers are within 1 point of Claude's own meter | **Pass.** Compared twice: within 1 point both times. Same reset times |
| 3a. Repeated checks don't raise your usage | **Pass.** 196 checks in one minute, no change to a tenth of a percent, 0 tokens |
| 3b. A check doesn't start a 5-hour window | **Pass.** The widget settled it by itself on 25 December 2026: a check while no window was running did not start one |
| 4. It works with optional traffic off and a separate profile | **Pass, with a change.** The four separate settings work. The all-in-one setting hides the limits |
| 5. It connects only to Anthropic | **Pass with the four settings.** Only `api.anthropic.com` was contacted |

**If 3b had failed**, the widget would have had to stop checking while no window is running. It would have shown 100% left until the next use of Claude. The code for that case stays, in case Claude Code changes.

## 9. Known costs

- **Signing in about once a month.** Anthropic says using Claude Code doesn't extend its sign-in. The test sign-in lasts about 30 days.
- **It can break.** Anthropic may change the report. The widget must then say so, not show wrong numbers.
- **Some processor time.** About 1.4 seconds per check when first measured, so at most 7 minutes a day at every 5 minutes. A check takes 1 to 4 seconds from start to finish.

## 10. What we borrow

All four projects are MIT licensed, so copying is allowed if their copyright notice stays with the copied part.

| Project | Borrow | Avoid |
|---|---|---|
| [vitaliy-shatskiy/claude-usage-widget](https://github.com/vitaliy-shatskiy/claude-usage-widget) | Staying behind windows on the desktop, careful reading of the report | Signing in to claude.ai inside the widget |
| [rodrigohpalmeirim/claude-taskbar-usage](https://github.com/rodrigohpalmeirim/claude-taskbar-usage) | Check timing: right after resets, longer waits after failures | Reading the sign-in, daily GitHub check |
| [paris-paraskevas/claude-usage-tracker](https://github.com/paris-paraskevas/claude-usage-tracker) | Forecast ideas and noticing resets | Phone relay, team sharing, online services |
| [CodeZeno/Claude-Code-Usage-Monitor](https://github.com/CodeZeno/Claude-Code-Usage-Monitor) | Keeping position across screen changes, clear error messages | Unlocking the desktop app's stored sign-in; sending a tiny chat message when a reset time is missing |

Only the parts of their code that fetch usage and contact other services were reviewed, not every line. Check the licence and the code again before copying anything.

## 11. Finished means

- Every mark in section 8 passes, including 3b.
- Every situation in section 4 has been shown on screen using sample data.
- Over a full day of use, a connection log shows none from the widget.
- It survives sleep, a restart, unplugging the monitor, Win + D and no internet.
- The widget itself stays under 75 MB of memory and close to 0% processor when its animation is paused.
- You can remove it completely using one short list of steps.

## 12. Build order

These are the main steps. The project's own plan, `docs/PLAN.md`, splits them into features and flows.

1. **Project setup.** Repository, build script, test script, and these two files in `docs`.
2. **Rules without a screen.** Read the report, then work out the stage, logs, colours, rounding, forecast, messages and situations. Test all of it with sample reports.
3. **Campfire on the desktop, with sample numbers.** A hidden test menu steps through every situation. **You approve the look before work continues.**
4. **Real numbers.** Connect Claude Code, then settle test 3b.
5. **Living on Windows.** Taskbar ring, menu, position memory, start with Windows and the firewall rule. **You approve the last two before they are added.**
6. **Full-day test**, then the README with short install and removal steps.

## 13. Your choices

The look and the icon are your decisions. The other three are assumptions you haven't objected to.

| Question | Answer |
|---|---|
| Which look? | Campfire, chosen |
| Reset icon | Hourglass, chosen |
| Which screen? | Laptop, top right |
| Is signing in about once a month acceptable? | Yes. If not, this design doesn't work |
| Keep the small taskbar ring as well? | Yes, for when windows cover the campfire |

## 14. Builder's notes

### The exact usage check

Checked on this laptop with Claude Code 2.1.355, installed at `%USERPROFILE%\.local\bin\claude.exe`. The sign-in end date needs 2.1.318 or later.

```
claude.exe -p /usage --output-format stream-json --verbose --safe-mode --strict-mcp-config --tools "" --no-session-persistence --max-budget-usd 0.01
```

- **Environment:** remove every inherited variable starting with `CLAUDE` or `ANTHROPIC`. Then set `CLAUDE_CONFIG_DIR` to `%USERPROFILE%\.claude-campfire`, and set the four settings in section 6 to `1`.
- **Process:** no window, input closed, output read as UTF-8, started in an empty folder.
- **Output:** one JSON object per line. The limits are in the line with `"type":"assistant"`, under `usage_report.rate_limits.limits`. The sign-in end date is `credential_expires_at` in the line with `"type":"result"`.
- **To sign in:** run `claude auth login --claudeai` with the same `CLAUDE_CONFIG_DIR`. You finish it in your browser. The widget only starts that command.

```json
{"rate_limits": {
  "limits": [
    {"kind": "session",    "group": "session", "percent": 30, "resets_at": "2030-01-01T15:00:00+00:00", "scope": null, "severity": "normal", "is_active": false},
    {"kind": "weekly_all", "group": "weekly",  "percent": 60, "resets_at": "2030-01-05T08:00:00+00:00", "scope": null, "severity": "normal", "is_active": true}
  ],
  "extra_usage": {"is_enabled": false, "monthly_limit": null, "used_credits": null, "utilization": null, "currency": null}
}}
```

- `percent` is what is **used**. The widget shows 100 minus that, never below 0.
- With no internet, `limits` is `null` while the exit code is still 0 and `is_error` is still false. `rate_limits` or `limits` is also `null` when Anthropic's server answers "too many requests" (seen 28 December 2026), so the two can't be told apart.
- With the all-in-one privacy setting and no saved reading, `rate_limits` itself is `null`.
- **Not seen yet:** the report when no 5-hour window is running. Accept a missing `session` entry or an empty `resets_at`, and save a real sample when it happens.
- Match limits by `kind`, and ignore kinds and fields you don't know.

### Test 3b: does a check start a window?

Run it after a 5-hour reset, before using Claude anywhere, including any Claude session doing this work. Check once, wait two minutes and check again. If a new reset time appears about 5 hours ahead, the check starts a window, so follow the rule in section 8. The widget has to run this itself and log the outcome, because any Claude session would start a window of its own.

### Building with only what Windows includes

- Use WPF with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`. A small WPF test program compiled and ran on this laptop. The WPF libraries are in its `WPF` subfolder.
- **That compiler stops at C# 5:** no `$"..."` strings, `?.`, `nameof` or expression-bodied members.
- It doesn't compile XAML files. Build the interface in code, or load XAML text with `XamlReader`.
- No NuGet packages and no .NET SDK. The tests are a small console program of our own.

### Laptop facts

- Windows 11 Home, dark theme, India Standard Time, with a battery.
- Laptop screen: 1920 × 1080. Monitor: 2560 × 1440, placed to the **left**. Either one can be the main screen, so positions can be negative numbers. Both are at 100% scaling, but handle other scaling too.

### Traps

- The Claude desktop app keeps private copies of new folders placed directly in `%LOCALAPPDATA%` or `%APPDATA%`, and of most registry changes under `HKCU`. A build started from inside the app can look installed when it isn't. Test start with Windows and saved settings by launching the widget from File Explorer.
- Only stop a Claude Code process the widget itself started. The desktop app and other sessions use the same program name.
- `campfire.html` draws a 160 × 120 area that starts 12 units down (`viewBox="0 12 160 120"`).

### Repository

```
docs/SPEC.md, docs/campfire.html, docs/PLAN.md
src/                    the widget
tests/, tests/samples/  test program and made-up reports
build.ps1, test.ps1     one command each
README.md, CLAUDE.md, THIRD_PARTY_NOTICES.md, .gitignore, .gitattributes
```

- The repository is public (the owner's decision, 23 December 2026).
- Never commit the `.claude-campfire` profile, build output, logs, or real reports that show an account, email or ID.
- Automatic checks on GitHub, if used, need a Windows runner. They only build and run the tests, with no sign-in and no real usage.
