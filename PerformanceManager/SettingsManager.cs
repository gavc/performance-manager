using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace PerformanceManager;

public static class SettingsManager
{
    private static readonly string UserSettingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PerformanceManager");
    private static readonly string UserSettingsPath = Path.Combine(UserSettingsFolder, "settings.json");
    private const string PolicyKeyPath = @"Software\Policies\PerformanceManager";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        var settings = new AppSettings();

        ApplyUserSettings(settings);
        ApplyRegistryPolicy(settings);
        Normalize(settings);

        return settings;
    }

    public static void Save(AppSettings settings)
    {
        Normalize(settings);

        var userSettings = new Dictionary<string, object?>();
        if (!IsManaged(nameof(AppSettings.DistractionKeywords))) userSettings[nameof(AppSettings.DistractionKeywords)] = settings.DistractionKeywords;
        if (!IsManaged(nameof(AppSettings.TimeLimitSeconds))) userSettings[nameof(AppSettings.TimeLimitSeconds)] = settings.TimeLimitSeconds;
        if (!IsManaged(nameof(AppSettings.EnableLogging))) userSettings[nameof(AppSettings.EnableLogging)] = settings.EnableLogging;
        if (!IsManaged(nameof(AppSettings.AllowPause))) userSettings[nameof(AppSettings.AllowPause)] = settings.AllowPause;

        if (userSettings.Count == 0)
        {
            if (File.Exists(UserSettingsPath))
            {
                File.Delete(UserSettingsPath);
            }
            return;
        }

        Directory.CreateDirectory(UserSettingsFolder);
        var json = JsonSerializer.Serialize(userSettings, JsonOptions);
        File.WriteAllText(UserSettingsPath, json);
    }

    public static bool IsManaged(string settingName)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(PolicyKeyPath);
            return key?.GetValueNames().Any(name => string.Equals(name, settingName, StringComparison.OrdinalIgnoreCase)) == true;
        }
        catch (Exception ex)
        {
            Logger.LogError($"Failed to read policy state for {settingName}", ex);
            return false;
        }
    }

    public static bool HasManagedSettings()
    {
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

    private static void ApplyUserSettings(AppSettings settings)
    {
        if (!File.Exists(UserSettingsPath))
        {
            return;
        }

        try
        {
            using var stream = File.OpenRead(UserSettingsPath);
            using var document = JsonDocument.Parse(stream);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            var root = document.RootElement;

            if (TryGetProperty(root, nameof(AppSettings.DistractionKeywords), out var keywordsElement) && keywordsElement.ValueKind == JsonValueKind.Array)
            {
                settings.DistractionKeywords = keywordsElement
                    .EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString())
                    .OfType<string>()
                    .ToList();
            }

            if (TryGetProperty(root, nameof(AppSettings.TimeLimitSeconds), out var timeLimitElement) && timeLimitElement.TryGetInt32(out var timeLimitSeconds))
            {
                settings.TimeLimitSeconds = timeLimitSeconds;
            }

            if (TryGetProperty(root, nameof(AppSettings.EnableLogging), out var loggingElement) && (loggingElement.ValueKind == JsonValueKind.True || loggingElement.ValueKind == JsonValueKind.False))
            {
                settings.EnableLogging = loggingElement.GetBoolean();
            }

            if (TryGetProperty(root, nameof(AppSettings.AllowPause), out var pauseElement) && (pauseElement.ValueKind == JsonValueKind.True || pauseElement.ValueKind == JsonValueKind.False))
            {
                settings.AllowPause = pauseElement.GetBoolean();
            }
        }
        catch (Exception ex)
        {
            Logger.LogError("Failed to read user settings", ex);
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

    private static bool TryGetProperty(JsonElement root, string propertyName, out JsonElement value)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static void Normalize(AppSettings settings)
    {
        settings.TimeLimitSeconds = Math.Max(1, settings.TimeLimitSeconds);
        settings.DistractionKeywords = settings.DistractionKeywords
            .Where(keyword => !string.IsNullOrWhiteSpace(keyword))
            .Select(keyword => keyword.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
