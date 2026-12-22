# Claude Campfire

A small Windows 11 desktop widget that shows how much of your Claude 5-hour and weekly limits is left.

**Status:** planning. There is no widget to run yet.

- [What it does](docs/SPEC.md)
- [How it looks](docs/campfire.html) (download it and open it in a browser)
- [The plan and its status](docs/PLAN.md)

## Build and test

It needs only what Windows 11 already includes.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File test.ps1
```

The results go into `build/`, which is never committed.
