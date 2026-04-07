using PerformanceManager;
using System.Drawing;
using System.IO;
using System.Windows; // For WPF MessageBox
using System.Windows.Forms; // For NotifyIcon
using Application = System.Windows.Forms.Application; 
using MessageBox = System.Windows.MessageBox; // Explicitly use WPF MessageBox

namespace PerformanceManager;

static class Program
{
    private static NotifyIcon? _notifyIcon;
    private static DistractionMonitor? _monitor;
    private static Mutex? _mutex;
    private static bool _ownsMutex;
    private static int _cleanupStarted;

    private static ToolStripMenuItem? _pauseMenu;

    [STAThread]
    static void Main()
    {
        // Global Exception Handling
        Application.ThreadException += (s, e) => Logger.LogError("Unhandled Thread Exception", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Logger.LogError("Unhandled Domain Exception", e.ExceptionObject as Exception);

        const string appName = "PerformanceManager_SingleInstance_Mutex";
        bool createdNew;

        _mutex = new Mutex(true, appName, out createdNew);
        _ownsMutex = createdNew;

        if (!createdNew)
        {
            // App is already running!
            MessageBox.Show("Performance Manager is already running in the background.", "Performance Manager", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        
        // Initialize Logger Settings
        var settings = SettingsManager.Load();
        Logger.IsEnabled = settings.EnableLogging;

        Logger.LogInfo("Application Started");

        // Setup System Tray Icon
        var trayIcon = LoadTrayIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = trayIcon,
            Text = "Performance Manager",
            Visible = true
        };

        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("Configure", null, (s, e) => ShowConfig());
        
        _pauseMenu = new ToolStripMenuItem("Pause Monitoring");
        _pauseMenu.DropDownItems.Add("15 Minutes", null, (s, e) => _monitor?.Pause(TimeSpan.FromMinutes(15)));
        _pauseMenu.DropDownItems.Add("30 Minutes", null, (s, e) => _monitor?.Pause(TimeSpan.FromMinutes(30)));
        _pauseMenu.DropDownItems.Add("1 Hour", null, (s, e) => _monitor?.Pause(TimeSpan.FromHours(1)));
        _pauseMenu.DropDownItems.Add("-");
        _pauseMenu.DropDownItems.Add("Resume", null, (s, e) => _monitor?.Resume());
        
        // Set initial visibility based on settings
        _pauseMenu.Visible = settings.AllowPause;
        
        contextMenu.Items.Add(_pauseMenu);

        contextMenu.Items.Add("-");
        contextMenu.Items.Add("About", null, (s, e) => ShowAbout());
        contextMenu.Items.Add("Exit", null, (s, e) => ExitApp());
        _notifyIcon.ContextMenuStrip = contextMenu;

        // Ensure cleanup on exit
        Application.ApplicationExit += (s, e) => Cleanup();

        // Start Monitoring
        _monitor = new DistractionMonitor(new AlertDispatcher());
        _monitor.Start();

        // Run the Windows Message Loop
        Application.Run();
    }

    private static void ShowAbout()
    {
        string version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.0.2";
        MessageBox.Show($"Performance Manager v{version}\n\nStay focused and productive!", "About", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static void ShowConfig()
    {
        var configWindow = new ConfigWindow();
        configWindow.ShowDialog();
    }

    public static void UpdateConfiguration(AppSettings settings)
    {
        Logger.IsEnabled = settings.EnableLogging;
        if (_pauseMenu != null)
        {
            _pauseMenu.Visible = settings.AllowPause;
        }
        _monitor?.ReloadSettings();
    }

    private static void ExitApp()
    {
        Logger.LogInfo("Application Exiting");
        Cleanup();
        Application.Exit();
    }

    private static Icon LoadTrayIcon()
    {
        string iconPath = Path.Combine(AppContext.BaseDirectory, "search.ico");

        if (File.Exists(iconPath))
        {
            try
            {
                return new Icon(iconPath);
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to load tray icon", ex);
            }
        }
        else
        {
            Logger.LogInfo($"Tray icon not found at {iconPath}. Using fallback icon.");
        }

        return (Icon)SystemIcons.Application.Clone();
    }

    private static void Cleanup()
    {
        if (Interlocked.Exchange(ref _cleanupStarted, 1) == 1)
        {
            return;
        }

        try
        {
            _monitor?.Stop();
        }
        catch (Exception ex)
        {
            Logger.LogError("Error stopping monitor", ex);
        }
        finally
        {
            _monitor = null;
        }

        try
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
            }
            _notifyIcon?.Dispose();
        }
        catch (Exception ex)
        {
            Logger.LogError("Error disposing notify icon", ex);
        }
        finally
        {
            _notifyIcon = null;
        }

        try
        {
            if (_ownsMutex)
            {
                _mutex?.ReleaseMutex();
            }
        }
        catch (Exception ex)
        {
            Logger.LogError("Error releasing mutex", ex);
        }
        finally
        {
            _mutex?.Dispose();
            _mutex = null;
            _ownsMutex = false;
        }
    }
}
