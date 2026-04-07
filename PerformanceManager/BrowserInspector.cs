using System.Windows.Automation;

namespace PerformanceManager;

public class BrowserInspector
{
    // Cache the last element to improve performance
    private AutomationElement? _lastWindow;
    private AutomationElement? _lastAddressBar;
    private readonly object _cacheLock = new();

    public string GetBrowserUrl(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return string.Empty;
        }

        try
        {
            lock (_cacheLock)
            {
                // If we are looking at a new window, refresh our cache
                if (_lastWindow == null || (int)_lastWindow.Current.NativeWindowHandle != (int)windowHandle)
                {
                    _lastWindow = AutomationElement.FromHandle(windowHandle);
                    _lastAddressBar = FindAddressBar(_lastWindow);
                }

                if (_lastAddressBar != null)
                {
                    // Using ValuePattern is the standard way to get text from an edit box
                    if (_lastAddressBar.TryGetCurrentPattern(ValuePattern.Pattern, out object patternObj))
                    {
                        var valuePattern = (ValuePattern)patternObj;
                        return valuePattern.Current.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // UI Automation can throw exceptions if elements disappear (e.g. tab closed)
            // Reset cache
            lock (_cacheLock)
            {
                _lastWindow = null;
                _lastAddressBar = null;
            }
            Logger.LogError("Failed to read browser URL", ex);
        }

        return string.Empty;
    }

    private AutomationElement? FindAddressBar(AutomationElement window)
    {
        var editCondition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit);
        var allEdits = window.FindAll(TreeScope.Descendants, editCondition);

        foreach (AutomationElement edit in allEdits)
        {
            if (IsLikelyAddressBar(edit))
            {
                return edit;
            }
        }

        return null;
    }

    private static bool IsLikelyAddressBar(AutomationElement element)
    {
        string name = element.Current.Name;

        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        if (!name.Contains("address", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("url", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return element.TryGetCurrentPattern(ValuePattern.Pattern, out _);
    }
}
