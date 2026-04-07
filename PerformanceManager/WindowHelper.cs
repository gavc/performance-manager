using System.Runtime.InteropServices;
using System.Text;

namespace PerformanceManager;

public static class WindowHelper
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public static IntPtr GetActiveWindowHandle()
    {
        return GetForegroundWindow();
    }

    public static string GetActiveWindowTitle(IntPtr handle)
    {
        const int nChars = 256;
        StringBuilder buff = new StringBuilder(nChars);

        if (GetWindowText(handle, buff, nChars) > 0)
        {
            return buff.ToString();
        }
        return string.Empty;
    }

    public static string GetActiveProcessName(IntPtr handle)
    {
        GetWindowThreadProcessId(handle, out uint processId);
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch
        {
            return string.Empty;
        }
    }
}
