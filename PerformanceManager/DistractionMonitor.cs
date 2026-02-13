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
    private readonly object _stateLock = new();

    public DistractionMonitor()
    {
        _browserInspector = new BrowserInspector();
        ReloadSettings();
    }

    public void Pause(TimeSpan duration)
    {
        lock (_stateLock)
        {
            _pausedUntil = DateTime.Now.Add(duration);
        }
        Logger.LogInfo($"Monitoring paused until {_pausedUntil}");
    }

    public void Resume()
    {
        lock (_stateLock)
        {
            _pausedUntil = DateTime.MinValue;
        }
        Logger.LogInfo("Monitoring resumed");
    }

    public void ReloadSettings()
    {
        var settings = SettingsManager.Load();
        var manager = new TimeManager(
            TimeSpan.FromSeconds(settings.TimeLimitSeconds),
            settings.DistractionKeywords
        );

        lock (_stateLock)
        {
            _timeManager = manager;
        }
    }

    public void Start()
    {
        if (_monitorTask != null && !_monitorTask.IsCompleted) return;

        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        _monitorTask = Task.Run(() => MonitorLoop(_cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();

        try
        {
            if (_monitorTask != null)
            {
                _monitorTask.Wait(TimeSpan.FromSeconds(2));
            }
        }
        catch (AggregateException ex)
        {
            Logger.LogError("Error stopping monitor task", ex.Flatten());
        }
        finally
        {
            _monitorTask = null;
        }

        _cts?.Dispose();
        _cts = null;
    }

    private void MonitorLoop(CancellationToken token)
    {
        var checkInterval = TimeSpan.FromSeconds(1);

        while (!token.IsCancellationRequested)
        {
            if (token.WaitHandle.WaitOne(checkInterval))
            {
                break;
            }

            DateTime pausedUntilSnapshot;
            TimeManager? managerSnapshot;

            lock (_stateLock)
            {
                pausedUntilSnapshot = _pausedUntil;
                managerSnapshot = _timeManager;
            }
            if (DateTime.Now < pausedUntilSnapshot) continue;

            try
            {
                if (managerSnapshot == null) continue;

                string activeProcess = WindowHelper.GetActiveProcessName();
                string activeTitle = WindowHelper.GetActiveWindowTitle();
                string activeUrl = string.Empty;

                // Only check URL if it's a browser
                if (activeProcess == "chrome" || activeProcess == "msedge")
                {
                    // Optimization: Check title first before doing expensive UIA
                    if (!managerSnapshot.IsDistraction(activeTitle, ""))
                    {
                        IntPtr handle = WindowHelper.GetActiveWindowHandle();
                        activeUrl = _browserInspector.GetBrowserUrl(handle);
                    }
                }

                if (managerSnapshot.IsDistraction(activeTitle, activeUrl))
                {
                    managerSnapshot.AddTime(checkInterval);

                    // Debug output
                    Logger.LogInfo($"[DISTRACTION] {activeTitle} | {activeUrl} ({managerSnapshot.GetStatus()})");

                    if (managerSnapshot.IsLimitExceeded())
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
                        managerSnapshot.Reset();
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
