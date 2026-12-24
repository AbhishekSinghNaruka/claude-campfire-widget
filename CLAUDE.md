# Claude Campfire

`docs/SPEC.md` decides what the widget does, `docs/campfire.html` decides how it looks, and `docs/PLAN.md` holds the features and their status. Read all three before changing code. Don't redesign.

## Commands

- Build: `powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1`
- Test: `powershell -NoProfile -ExecutionPolicy Bypass -File test.ps1`

## Privacy rules (pass or fail, from section 7 of the spec)

1. The widget has no code for using the internet.
2. A Windows Firewall rule also blocks it. Ask the owner before adding the rule.
3. Never open, copy, store or log the Claude sign-in.
4. Never read the owner's chats, projects or files.
5. No outside packages, analytics or self-updating. Use only what Windows includes.
6. The widget writes to one folder only. The one exception the owner allowed is the Startup shortcut for "Start with Windows". Its log holds times and error types, never usage numbers or account details.
7. Everything must be removable with the short list of steps in the README.

If a feature needs one of these broken, stop and ask the owner.

## Code

- C# 5 only: no `$"..."`, `?.`, `nameof` or expression-bodied members. No XAML files.
- Only stop a Claude Code process that the widget itself started.
- Never show an old or guessed number as if it were live.

## Git

- Each feature has its own branch and worktree, and changes only the files it owns in `docs/PLAN.md`.
- A step goes into `main` only after the owner says yes, and only through a GitHub pull request. Never push to `main` directly.
- Never commit the `.claude-campfire` folder, account details, real usage reports, logs or build output.
