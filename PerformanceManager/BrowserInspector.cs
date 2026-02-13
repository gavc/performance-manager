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
        // Strategy: Look for an "Edit" control. 
        // Chrome/Edge usually name it "Address and search bar"
        
        var condition = new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
            new PropertyCondition(AutomationElement.NameProperty, "Address and search bar")
        );

        // Try to find it directly first (faster)
        var element = window.FindFirst(TreeScope.Descendants, condition);
        
        if (element == null)
        {
            // Fallback: Just look for the first Edit control that contains "http" or is editable
            // This is a broader search if the specific name fails
            var editCondition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit);
            var allEdits = window.FindAll(TreeScope.Descendants, editCondition);
            
            foreach (AutomationElement edit in allEdits)
            {
                // You could add more logic here to verify if it's the address bar
                return edit; 
            }
        }

        return element;
    }
}
