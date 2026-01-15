# Plan: Enterprise Registry Support for PerformanceManager

## Goal
Implement a configuration hierarchy that prioritizes Enterprise Registry Policies (GPO) over local user settings. This allows administrators to enforce settings while allowing home users to configure the application freely.

## Strategy: Configuration Hierarchy
The application will load settings in the following order of precedence (highest wins):
1.  **Enterprise Policy (Registry):** `HKLM\Software\Policies\PerformanceManager`
    *   If keys exist here, they override all other settings.
    *   The application enters "Enterprise Mode" (UI Locked).
2.  **User Settings (AppData):** `%LocalAppData%\PerformanceManager\settings.json`
    *   Writable by the standard user.
3.  **Global Defaults (Program Folder):** `AppDomain.BaseDirectory\settings.json`
    *   Read-only defaults deployed with the app.

## Registry Key Definitions
**Root Key:** `HKEY_LOCAL_MACHINE\SOFTWARE\Policies\PerformanceManager`

| Setting Name | Registry Type | Value Data | Description |
| :--- | :--- | :--- | :--- |
| `TimeLimitSeconds` | `DWORD` | Integer (e.g., `3600`) | Daily time limit in seconds. |
| `RunOnStartup` | `DWORD` | `0` or `1` | Enforces run on startup behavior. |
| `EnableLogging` | `DWORD` | `0` or `1` | Enables/Disables activity logging. |
| `AllowPause` | `DWORD` | `0` or `1` | Allows/Disallows pausing the monitor. |
| `DistractionKeywords` | `REG_MULTI_SZ` | List of strings | List of window titles/keywords to monitor. |

## Implementation Steps

### Step 1: Update `SettingsManager.cs`
*   Add constant `PolicyKeyPath`.
*   Update `Load()` method:
    1.  Load from `settings.json` (AppData or BaseDirectory).
    2.  Call new method `ApplyRegistryPolicy(settings)` to override values.
*   Implement `ApplyRegistryPolicy(AppSettings settings)`:
    *   Open `HKLM` subkey.
    *   Read `DWORD` values for `TimeLimitSeconds`, `RunOnStartup`, `EnableLogging`, `AllowPause`.
    *   Read `Multi-String` value for `DistractionKeywords` and convert to `List<string>`.
*   Implement `IsManaged()`:
    *   Return `true` if the Policy key exists and has values.
*   Update `Save()`:
    *   Ensure it only writes to `%LocalAppData%`.

### Step 2: Update `ConfigWindow.xaml.cs`
*   Modify Constructor:
    *   After initialization, call `SettingsManager.IsManaged()`.
*   Implement `CheckEnterpriseLock()`:
    *   If managed:
        *   Append "(Managed)" to Window Title.
        *   Disable UI Controls:
            *   `SldTimeLimit`
            *   `ChkEnableLogging`
            *   `ChkAllowPause`
            *   `ChkRunOnStartup`
            *   Distraction List controls (`ListBox`, `Add`, `Remove`, `TextBox`).
        *   Disable `BtnSave`.
        *   Show a `MessageBox` informing the user that settings are managed by the organization.

### Step 3: Verification
*   **Home User Test:** Ensure app works normally and saves to AppData when no registry keys exist.
*   **Enterprise Test:**
    *   Create a `test_policy.reg` file with sample values.
    *   Apply registry keys.
    *   Launch app and verify UI is locked and values match the registry.
