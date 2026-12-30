# Save Life

[中文](README.md)

A lightweight Windows tray reminder tool: on Chinese statutory workdays within your work hours, it pops up reminder cards at each reminder's own cadence, or opens a specified web page / local page in the default browser.

The app has no main window, stays in the system tray, and runs as a single instance; the release artifact is a **standalone single exe** that runs on double-click.

## Features

- **Workday awareness**: determines workdays from Chinese statutory holidays and adjusted workdays — no interruption on holidays, reminders run as usual on adjusted workdays. Holiday data is fetched automatically from the internet ([holiday-cn](https://github.com/NateScarlet/holiday-cn) public data) and cached; when offline or the fetch fails, the last cache is used, and without a cache it falls back to Monday–Friday. Can be turned off with the "Holiday check" toggle in Basic Settings; when off, reminders run every day within the work hours.
- **Independent cadence per reminder**: each reminder has its own interval (default 30 minutes) and is timed independently; multiple reminders can fire at the same time. On save, the interval must be greater than 0 and less than the work-hours length.
- **Two actions**:
  - **Popup**: a topmost card in the bottom-right corner that does not steal focus; multiple triggered items stack automatically. Optional sound and auto-close seconds (0 = close manually). Each reminder can override the auto-close seconds in its edit dialog (-1 = inherit the basic setting, 0 = do not auto-close).
  - **Open page**: opens a URL or local file/page path in the default browser; can require a click confirmation before opening (the popup shows a button) or open automatically when due.
- **Missed is dropped**: trigger points missed during sleep, shutdown, pause, outside work hours, or on non-workdays are not replayed; timing restarts after recovery, so no reminder storms.
- **Global settings**: work hours (default 08:30–17:30), popup auto-close (default 0 s, manual close), holiday check (on by default), popup sound (off by default), launch at startup; the collapsible group in Basic Settings is expanded by default and can be collapsed with the button at its top-right; the settings window has a fixed height while the reminder card shrinks to fit its items (at most 4 reminder rows are shown before scrolling, or 5 rows when Basic Settings is collapsed).
- **Tray control**: right-click the tray icon to pause/resume, open settings, or exit; double-click to open settings.

## Requirements

- Windows 10 1809+ / Windows 11 (x64)
- The release is a self-contained single file and **requires no .NET runtime**
- Internet access is needed to fetch holiday data (fetch failure degrades gracefully and does not affect reminders)

## Download & Usage

1. Download `SaveLife.exe` from Releases and double-click to run (an unsigned exe may be blocked by SmartScreen on first run; choose "More info → Run anyway").
2. The app starts in the tray without showing a main window; right-click or double-click the tray icon to open settings.
3. Maintain work hours and the reminder list in settings; changes take effect immediately after saving.
4. To exit, use "Exit" from the tray menu.

### Config & Data

All data is stored in `%APPDATA%\SaveLife\`:

| File | Description |
|---|---|
| `config.json` | Reminder configuration (work hours, reminder list, popup settings, etc.) |
| `state.json` | Runtime state (pause state, etc.) |
| `holidays\<year>.json` | Holiday data cache |

Launch at startup is written to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\SaveLife`, pointing to the current exe path. If you move the exe, toggle "Launch at startup" off and on again in settings.

## Build

Requires [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
# Build
dotnet build SaveLife.slnx

# Run unit tests
dotnet test SaveLife.slnx

# Publish self-contained single exe (outputs dist\SaveLife.exe, ~75 MB)
dotnet publish src/SaveLife/SaveLife.csproj -c Release -p:PublishProfile=win-x64-single-file
```

The publish profile lives at `src/SaveLife/Properties/PublishProfiles/win-x64-single-file.pubxml`: self-contained, single file, compressed, no pdb.

## Project Structure

```
src/SaveLife/
  App.xaml(.cs)          Entry point and single-instance guard
  Themes/                Design tokens, control styles, icon resources
  Tray/                  Tray controller, startup registration
  UI/                    Settings window, reminder popups, tray menu, custom controls
  Services/              Scheduler, config store, holiday service, action dispatcher
  Models/                Config and state models
tests/SaveLife.Tests/    Unit tests (xUnit)
```

## Third-party Data

Workday determination relies on Chinese holiday public data provided by [NateScarlet/holiday-cn](https://github.com/NateScarlet/holiday-cn), fetched via jsDelivr CDN with a fallback to raw.githubusercontent.

## License

[MIT](LICENSE)
