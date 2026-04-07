using System.IO;

namespace PerformanceManager;

public static class Logger
{
    private static readonly string LogFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PerformanceManager");
    private static readonly string LogFile = Path.Combine(LogFolder, "app.log");
    private static readonly object _lock = new();

    public static bool IsEnabled { get; set; } = false;

    public static void LogInfo(string message) => WriteLog("INFO", message);
    public static void LogError(string message, Exception? ex = null) => WriteLog("ERROR", $"{message} {ex}", true);

    private static void WriteLog(string level, string message, bool force = false)
    {
        if (!IsEnabled && !force) return;

        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(LogFolder);
                
                // Simple rotation: if > 5MB, rotate to .bak
                var fileInfo = new FileInfo(LogFile);
                if (fileInfo.Exists && fileInfo.Length > 5 * 1024 * 1024)
                {
                    var backupPath = LogFile + ".bak";
                    File.Copy(LogFile, backupPath, overwrite: true);
                    fileInfo.Delete();
                }

                string logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(LogFile, logEntry);
            }
        }
        catch
        {
            // Fail silently - logging shouldn't crash the app
        }
    }
}
