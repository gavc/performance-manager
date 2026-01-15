using System.Windows;
using Microsoft.Win32;

namespace PerformanceManager;

public partial class ConfigWindow : Window
{
    private AppSettings _settings;
    private const string RegistryKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "PerformanceManager";

    public ConfigWindow()
    {
        InitializeComponent();
        _settings = SettingsManager.Load();
        LoadUI();
        CheckStartupStatus();
        
        // Move check to Loaded event so the window is visible behind the message
        this.Loaded += (s, e) => CheckEnterpriseLock();
    }

    private void CheckEnterpriseLock()
    {
        if (SettingsManager.IsManaged())
        {
            this.Title += " (Managed by Organization)";
            
            // Lock the UI controls
            SldTimeLimit.IsEnabled = false;
            ChkEnableLogging.IsEnabled = false;
            ChkAllowPause.IsEnabled = false;
            
            // Lock Distraction Word controls
            LstKeywords.IsEnabled = false;
            BtnAdd.IsEnabled = false;
            BtnRemove.IsEnabled = false;
            TxtNewKeyword.IsEnabled = false;
            
            // Disable Save so they can't even try to write to AppData
            BtnSave.IsEnabled = false;
            BtnSave.Content = "Locked";
            
            // Inform the user
            System.Windows.MessageBox.Show("This application is managed by your administrator. Settings cannot be changed.", 
                            "Enterprise Mode", 
                            MessageBoxButton.OK, 
                            MessageBoxImage.Information);
        }
    }

    private void CheckStartupStatus()
    {
        // 1. Check Local Machine (All Users) - Requires Admin to change
        // We use OpenSubKey with 'false' because we only want to read, not write
        using var hklmKey = Registry.LocalMachine.OpenSubKey(RegistryKeyPath, false);
        bool isSystemWide = hklmKey?.GetValue(AppName) != null;

        if (isSystemWide)
        {
            // If set for All Users, show as checked but DISABLE the control.
            // The user cannot override a machine-wide setting from here without Admin rights.
            ChkRunOnStartup.IsChecked = true;
            ChkRunOnStartup.IsEnabled = false;
            ChkRunOnStartup.ToolTip = "This setting is managed by your Administrator (System-wide installation).";
        }
        else
        {
            // 2. Check Current User - User can change this
            using var hkcuKey = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, false);
            bool isCurrentUser = hkcuKey?.GetValue(AppName) != null;

            ChkRunOnStartup.IsChecked = isCurrentUser;
            ChkRunOnStartup.IsEnabled = true;
            ChkRunOnStartup.ToolTip = "Run Performance Manager when I log in.";
        }
    }

    private void LoadUI()
    {
        LstKeywords.ItemsSource = null;
        LstKeywords.ItemsSource = _settings.DistractionKeywords;
        SldTimeLimit.Value = _settings.TimeLimitSeconds;
        ChkEnableLogging.IsChecked = _settings.EnableLogging;
        ChkAllowPause.IsChecked = _settings.AllowPause;
        // ChkRunOnStartup.IsChecked is now handled by CheckStartupStatus
        UpdateLabel();
    }

    private void SetRunOnStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, true);
            if (enable)
            {
                string? path = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(path))
                {
                    key?.SetValue(AppName, $"\"{path}\"");
                }
            }
            else
            {
                key?.DeleteValue(AppName, false);
            }
        }
        catch (Exception ex)
        {
            Logger.LogError("Failed to update startup settings", ex);
            System.Windows.MessageBox.Show($"Failed to update startup settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UpdateLabel()
    {
        LblTimeLimit.Text = $"{(int)SldTimeLimit.Value} seconds";
    }

    private void SldTimeLimit_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateLabel();
    }

    private void BtnAdd_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(TxtNewKeyword.Text))
        {
            _settings.DistractionKeywords.Add(TxtNewKeyword.Text.Trim());
            RefreshList();
            TxtNewKeyword.Clear();
        }
    }

    private void BtnRemove_Click(object sender, RoutedEventArgs e)
    {
        if (LstKeywords.SelectedItem is string selected)
        {
            _settings.DistractionKeywords.Remove(selected);
            RefreshList();
        }
    }

    private void RefreshList()
    {
        LstKeywords.ItemsSource = null;
        LstKeywords.ItemsSource = _settings.DistractionKeywords;
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        _settings.TimeLimitSeconds = (int)SldTimeLimit.Value;
        _settings.EnableLogging = ChkEnableLogging.IsChecked == true;
        _settings.AllowPause = ChkAllowPause.IsChecked == true;
        SettingsManager.Save(_settings);
        
        // Only attempt to modify registry if the control is enabled
        if (ChkRunOnStartup.IsEnabled)
        {
            SetRunOnStartup(ChkRunOnStartup.IsChecked == true);
        }

        // Update the running instance
        Program.UpdateConfiguration(_settings);
        
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
