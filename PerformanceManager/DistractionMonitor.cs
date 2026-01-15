using System.Windows; // For MessageBox
using MessageBox = System.Windows.MessageBox;

namespace PerformanceManager;

public class DistractionMonitor
{
    private readonly BrowserInspector _browserInspector;
    private TimeManager? _timeManager;
    private CancellationTokenSource? _cts;
    private Task? _monitorTask;
    private DateTime _pausedUntil = DateTime.MinValue;

    public DistractionMonitor()
    {
        _browserInspector = new BrowserInspector();
        ReloadSettings();
    }

    public void Pause(TimeSpan duration)
    {
        _pausedUntil = DateTime.Now.Add(duration);
        Logger.LogInfo($"Monitoring paused until {_pausedUntil}");
    }

    public void Resume()
    {
        _pausedUntil = DateTime.MinValue;
        Logger.LogInfo("Monitoring resumed");
    }

    public void ReloadSettings()
    {
        var settings = SettingsManager.Load();
        _timeManager = new TimeManager(
            TimeSpan.FromSeconds(settings.TimeLimitSeconds),
            settings.DistractionKeywords
        );
    }

    public void Start()
    {
        if (_monitorTask != null && !_monitorTask.IsCompleted) return;

        _cts = new CancellationTokenSource();
        _monitorTask = Task.Run(() => MonitorLoop(_cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        _monitorTask?.Wait();
    }

    private void MonitorLoop(CancellationToken token)
    {
        var checkInterval = TimeSpan.FromSeconds(1);

        while (!token.IsCancellationRequested)
        {
            Thread.Sleep(checkInterval);

            if (DateTime.Now < _pausedUntil) continue;

            try
            {
                if (_timeManager == null) continue;

                string activeProcess = WindowHelper.GetActiveProcessName();
                string activeTitle = WindowHelper.GetActiveWindowTitle();
                string activeUrl = string.Empty;

                // Only check URL if it's a browser
                if (activeProcess == "chrome" || activeProcess == "msedge")
                {
                    // Optimization: Check title first before doing expensive UIA
                    if (!_timeManager.IsDistraction(activeTitle, ""))
                    {
                        IntPtr handle = WindowHelper.GetActiveWindowHandle();
                        activeUrl = _browserInspector.GetBrowserUrl(handle);
                    }
                }

                if (_timeManager.IsDistraction(activeTitle, activeUrl))
                {
                    _timeManager.AddTime(checkInterval);

                    // Debug output
                    Logger.LogInfo($"[DISTRACTION] {activeTitle} | {activeUrl} ({_timeManager.GetStatus()})");

                    if (_timeManager.IsLimitExceeded())
                    {
                        Logger.LogInfo("Limit exceeded. Showing alert.");
                        // Show MessageBox (Blocking)
                        MessageBox.Show(
                            "You have been on a distraction site for too long.\n\nPlease return to work.",
                            "Performance Manager",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning,
                            MessageBoxResult.OK,
                            System.Windows.MessageBoxOptions.DefaultDesktopOnly);

                        // Reset after OK is clicked
                        _timeManager.Reset();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("Error in monitoring loop", ex);
            }
        }
    }
}
