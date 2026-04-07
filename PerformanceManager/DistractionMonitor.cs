namespace PerformanceManager;

public class DistractionMonitor
{
    private readonly BrowserInspector _browserInspector;
    private readonly TimeManager _timeManager;
    private readonly AlertDispatcher _alertDispatcher;
    private CancellationTokenSource? _cts;
    private Task? _monitorTask;
    private DateTime _pausedUntil = DateTime.MinValue;
    private readonly object _stateLock = new();

    public DistractionMonitor(AlertDispatcher alertDispatcher)
    {
        _browserInspector = new BrowserInspector();
        _alertDispatcher = alertDispatcher;

        var settings = SettingsManager.Load();
        _timeManager = new TimeManager(
            TimeSpan.FromSeconds(settings.TimeLimitSeconds),
            settings.DistractionKeywords
        );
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
        _timeManager.UpdateSettings(
            TimeSpan.FromSeconds(settings.TimeLimitSeconds),
            settings.DistractionKeywords
        );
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
        var cts = _cts;
        var monitorTask = _monitorTask;

        _cts = null;
        _monitorTask = null;

        cts?.Cancel();

        try
        {
            if (monitorTask != null)
            {
                monitorTask.Wait(TimeSpan.FromSeconds(2));
            }
        }
        catch (AggregateException ex)
        {
            Logger.LogError("Error stopping monitor task", ex.Flatten());
        }

        cts?.Dispose();
    }

    private void MonitorLoop(CancellationToken token)
    {
        var checkInterval = TimeSpan.FromSeconds(1);

        while (!WaitForNextCheck(token, checkInterval))
        {
            if (IsPaused()) continue;

            try
            {
                ProcessActiveWindow(checkInterval);
            }
            catch (Exception ex)
            {
                Logger.LogError("Error in monitoring loop", ex);
            }
        }
    }

    private static bool WaitForNextCheck(CancellationToken token, TimeSpan checkInterval)
    {
        return token.WaitHandle.WaitOne(checkInterval);
    }

    private bool IsPaused()
    {
        DateTime pausedUntilSnapshot;

        lock (_stateLock)
        {
            pausedUntilSnapshot = _pausedUntil;
        }

        return DateTime.Now < pausedUntilSnapshot;
    }

    private void ProcessActiveWindow(TimeSpan checkInterval)
    {
        var activeWindow = CaptureActiveWindow();
        string activeUrl = GetActiveUrl(activeWindow.Handle, activeWindow.ProcessName, activeWindow.Title);

        if (!_timeManager.IsDistraction(activeWindow.Title, activeUrl))
        {
            return;
        }

        if (_alertDispatcher.IsAlertVisible)
        {
            return;
        }

        _timeManager.AddTime(checkInterval);
        Logger.LogInfo($"[DISTRACTION] {activeWindow.Title} | {activeUrl} ({_timeManager.GetStatus()})");

        if (_timeManager.IsLimitExceeded() && _alertDispatcher.TryShowLimitExceededAlert(OnAlertDismissed))
        {
            Logger.LogInfo("Limit exceeded. Showing alert.");
        }
    }

    private static (IntPtr Handle, string ProcessName, string Title) CaptureActiveWindow()
    {
        IntPtr handle = WindowHelper.GetActiveWindowHandle();
        string processName = WindowHelper.GetActiveProcessName(handle);
        string title = WindowHelper.GetActiveWindowTitle(handle);
        return (handle, processName, title);
    }

    private string GetActiveUrl(IntPtr handle, string activeProcess, string activeTitle)
    {
        if (!IsSupportedBrowser(activeProcess))
        {
            return string.Empty;
        }

        if (_timeManager.IsDistraction(activeTitle, string.Empty))
        {
            return string.Empty;
        }

        return _browserInspector.GetBrowserUrl(handle);
    }

    private static bool IsSupportedBrowser(string activeProcess)
    {
        return activeProcess == "chrome" || activeProcess == "msedge";
    }

    private void OnAlertDismissed()
    {
        _timeManager.Reset();
    }
}
