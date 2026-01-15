# Performance Manager

Performance Manager is a background utility designed to monitor web browser usage (Chrome, Edge) and track time spent on specific "distraction" websites. When a time limit is exceeded, it displays a polite warning message to the user.

## Features

- **Browser Monitoring**: Monitors window titles and URLs for Microsoft Edge and Google Chrome using UI Automation.
- **Distraction Tracking**: Tracks cumulative time spent on configured keywords (e.g., "reddit", "news").
- **Background Operation**: Runs silently in the system tray.
- **Configurable**: Settings for keywords, time limits, logging, and pause functionality.
- **Enterprise Ready**: Supports system-wide deployment via Registry, single-instance enforcement, and file-based logging.

## Configuration

### Settings File
Configuration is stored in a JSON file located in the user's Local AppData folder:
`%LocalAppData%\PerformanceManager\settings.json`

**Example `settings.json`:**
```json
{
  "DistractionKeywords": [
    "news.com.au",
    "reddit",
    "facebook"
  ],
  "TimeLimitSeconds": 300,
  "EnableLogging": false,
  "AllowPause": true
}
```

### GUI Configuration
Right-click the System Tray icon and select **Configure** to open the settings window.
- **Keywords**: Add or remove terms to monitor.
- **Time Limit**: Set the threshold for the warning message.
- **Run on Startup**: Toggle automatic startup (see Registry section below).
- **Logging**: Enable/disable debug logging.
- **Allow Pause**: Enable/disable the ability to pause monitoring from the tray menu.

## Registry & Startup

The application uses the standard Windows Run key for startup. It employs "Smart Detection" to handle both User and Admin installations.

**Registry Key Path:**
`SOFTWARE\Microsoft\Windows\CurrentVersion\Run`

**Value Name:**
`PerformanceManager`

**Logic:**
1.  **HKLM (Local Machine)**: The app first checks `HKEY_LOCAL_MACHINE`. If the value exists here, it indicates a system-wide installation (e.g., via GPO or Admin install).
    - *Behavior*: The "Run on Startup" checkbox in the UI will be **checked and disabled**. The user cannot override this setting.
2.  **HKCU (Current User)**: If not found in HKLM, the app checks `HKEY_CURRENT_USER`.
    - *Behavior*: The user can toggle the "Run on Startup" checkbox, which adds/removes the value in their personal registry hive.

## Logging

Logs are stored in:
`%LocalAppData%\PerformanceManager\app.log`

- **Rotation**: The log file is automatically deleted and recreated if it exceeds 5MB.
- **Toggle**: Logging is disabled by default to save disk space. It can be enabled via the Configuration window.

## Technical Details

- **Single Instance**: Uses a named Mutex (`PerformanceManager_SingleInstance_Mutex`) to ensure only one instance runs at a time.
- **UI Automation**: Uses `System.Windows.Automation` to inspect browser address bars. Note that this requires the application to run with sufficient privileges to inspect other windows (standard user is usually fine for user-level processes).
