# Performance Manager

Performance Manager is a Windows background utility that watches the active browser window, checks it against a configured list of distraction keywords, and warns the user when they have spent too long on matching sites.

The app is designed to live in the system tray, run as a single instance, and support both personal and enterprise-managed deployments.

## Current Status

- Beta-ready runtime refactor completed.
- Settings now use a simpler model: code defaults, optional per-user JSON, then optional enterprise policy overrides.
- Monitoring state is preserved when settings are reloaded instead of resetting the distraction timer.
- Warning alerts are dispatched outside the monitoring loop so the background poller stays simpler and safer.

## Features

- **Browser monitoring**: Checks the active Microsoft Edge or Google Chrome window title and, when possible, the address bar URL using UI Automation.
- **Distraction tracking**: Tracks cumulative time spent on configured keywords such as domains, site names, or title fragments.
- **Background operation**: Runs in the system tray with Configure, About, Pause, Resume, and Exit actions.
- **Configurable behavior**: Supports keyword editing, time limit changes, logging, pause support, and run-on-startup.
- **Enterprise policy overlay**: Supports per-setting policy control through the Windows registry.
- **Single-instance behavior**: Prevents multiple copies of the app from running at the same time.
- **Log rotation**: Keeps the current log plus one backup log file.

## Supported Browsers

The current beta explicitly supports:

- Microsoft Edge (`msedge`)
- Google Chrome (`chrome`)

URL detection is intentionally strict. If the app cannot confidently identify the browser address bar, it falls back to title matching instead of guessing from arbitrary text boxes in the browser UI.

## Configuration Model

Performance Manager now uses a 3-layer effective settings model:

1. Code defaults built into the app.
2. Optional user settings stored in `%LocalAppData%\PerformanceManager\settings.json`.
3. Optional enterprise policy values in `HKLM\Software\Policies\PerformanceManager` that override individual settings.

In practice, the user JSON provides personal overrides, and registry policy wins only for the specific fields that are managed.

### User Settings File

User configuration is stored in:

`%LocalAppData%\PerformanceManager\settings.json`

Example:

```json
{
  "DistractionKeywords": [
    "news.com.au",
    "reddit.com",
    "facebook.com"
  ],
  "TimeLimitSeconds": 300,
  "EnableLogging": false,
  "AllowPause": true
}
```

Notes:

- Invalid or blank keywords are normalized out when settings are loaded or saved.
- The time limit is clamped to a minimum of 1 second.
- If a setting is enterprise-managed, that field is not persisted back into the user JSON file.

## Configuration UI

Right-click the tray icon and choose **Configure**.

Available settings:

- **Distraction Keywords**: Add or remove keywords that match page titles or URLs.
- **Time Limit**: Set the allowed distraction time in seconds before a warning is shown.
- **Run on Startup**: Toggle current-user startup registration when not controlled by a machine-wide install.
- **Enable Logging**: Turn file logging on or off.
- **Allow Pause**: Show or hide the pause options in the tray menu.

If enterprise policy manages a setting, that control is disabled individually and marked as managed by the organization. The whole config window is no longer locked just because one policy value exists.

## Enterprise Policy

Enterprise policy is read from:

`HKLM\Software\Policies\PerformanceManager`

Supported policy values:

- `DistractionKeywords` as `REG_MULTI_SZ`
- `TimeLimitSeconds` as `REG_DWORD`
- `EnableLogging` as `REG_DWORD` using `0` or `1`
- `AllowPause` as `REG_DWORD` using `0` or `1`

Policy behavior:

- Policy overrides only the fields that are present.
- Unmanaged fields remain editable by the user.
- Managed fields are shown in the UI but disabled.

## Startup Behavior

Run-on-startup uses the standard Windows Run key:

`SOFTWARE\Microsoft\Windows\CurrentVersion\Run`

Value name:

`PerformanceManager`

Behavior:

1. If the value exists under `HKEY_LOCAL_MACHINE`, the app treats startup as system-managed and disables the checkbox in the UI.
2. Otherwise, the app reads and writes the value under `HKEY_CURRENT_USER` for the current user.

## Logging

Logs are stored in:

- `%LocalAppData%\PerformanceManager\app.log`
- `%LocalAppData%\PerformanceManager\app.log.bak`

Behavior:

- Logging is disabled by default.
- When `app.log` grows beyond 5 MB, it is copied to `app.log.bak` and a fresh `app.log` is started.
- Only one backup log is kept.
- Error logging is forced for internal failures even if general logging is disabled.

## Runtime Behavior

- The app uses a named mutex, `PerformanceManager_SingleInstance_Mutex`, to enforce a single running instance.
- Tray icon loading is resolved from the application base directory and falls back to a default system icon if `search.ico` is unavailable.
- The monitoring loop keeps one long-lived timing state object, so reloading settings does not wipe accumulated distraction time.
- Warning alerts are shown through a dedicated alert dispatcher rather than directly from the polling loop.

## Technical Notes

- URL inspection uses `System.Windows.Automation` and depends on access to the active browser window's automation tree.
- Standard user rights are usually sufficient when inspecting user-level browser processes.
- If URL detection is unavailable for a given page or browser state, title matching still applies.

## Build and Run

From the repository root:

```powershell
dotnet build
dotnet run --project .\PerformanceManager\PerformanceManager.csproj
```
