using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace PerformanceManager;

public static class SettingsManager
{
    // 1. User-specific settings (Writable by Home User)
    private static readonly string UserSettingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PerformanceManager");
    private static readonly string UserSettingsPath = Path.Combine(UserSettingsFolder, "settings.json");

    // 2. Global defaults (Read-only for standard users, set by Installer/Admin)
    private static readonly string GlobalSettingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");

    // 3. Enterprise Policy (Registry - Highest Priority)
    private const string PolicyKeyPath = @"Software\Policies\PerformanceManager";

    public static AppSettings Load()
    {
        var settings = new AppSettings();

        // Step A: Load Global Defaults (if installed)
        if (File.Exists(GlobalSettingsPath))
        {
            try
            {
                var json = File.ReadAllText(GlobalSettingsPath);
                var globalSettings = JsonSerializer.Deserialize<AppSettings>(json);
                if (globalSettings != null) settings = globalSettings;
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to read global settings", ex);
            }
        }

        // Step B: Load User Overrides (if they exist)
        if (File.Exists(UserSettingsPath))
        {
            try
            {
                var json = File.ReadAllText(UserSettingsPath);
                var userSettings = JsonSerializer.Deserialize<AppSettings>(json);
                if (userSettings != null) settings = userSettings;
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to read user settings", ex);
            }
        }

        // Step C: Apply Enterprise Policy (Overrides everything)
        ApplyRegistryPolicy(settings);

        return settings;
    }

    public static void Save(AppSettings settings)
    {
        // We ONLY save to AppData. We never write to Program Files or Registry.
        if (!Directory.Exists(UserSettingsFolder))
        {
            Directory.CreateDirectory(UserSettingsFolder);
        }

        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(UserSettingsPath, json);
    }

    public static bool IsManaged()
    {
        // If the registry key exists and has values, we are in "Enterprise Mode"
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(PolicyKeyPath);
            return key != null && key.ValueCount > 0;
        }
        catch (Exception ex)
        {
            Logger.LogError("Failed to read policy registry key", ex);
            return false;
        }
    }

    private static void ApplyRegistryPolicy(AppSettings settings)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(PolicyKeyPath);
            if (key != null)
            {
                // If these keys exist, they override the file settings
                if (key.GetValue("TimeLimitSeconds") is int tl) settings.TimeLimitSeconds = tl;
                if (key.GetValue("EnableLogging") is int el) settings.EnableLogging = el == 1;
                if (key.GetValue("AllowPause") is int ap) settings.AllowPause = ap == 1;

                // Parse Distraction Words (REG_MULTI_SZ -> string[])
                if (key.GetValue("DistractionKeywords") is string[] words)
                {
                    settings.DistractionKeywords = words
                        .Where(w => !string.IsNullOrWhiteSpace(w))
                        .ToList();
                }
            }
        }
        catch (Exception ex)
        {
            Logger.LogError("Failed to apply registry policy", ex);
        }
    }
}
