using System.Threading;
using System.Windows;
using MessageBox = System.Windows.MessageBox;

namespace PerformanceManager;

public sealed class AlertDispatcher
{
    private int _isAlertVisible;

    public bool IsAlertVisible => Volatile.Read(ref _isAlertVisible) == 1;

    public bool TryShowLimitExceededAlert(Action onDismissed)
    {
        if (Interlocked.CompareExchange(ref _isAlertVisible, 1, 0) != 0)
        {
            return false;
        }

        var alertThread = new Thread(() =>
        {
            try
            {
                MessageBox.Show(
                    "You have been on a distraction site for too long.\n\nPlease return to work.",
                    "Performance Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning,
                    MessageBoxResult.OK,
                    System.Windows.MessageBoxOptions.DefaultDesktopOnly);
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to display distraction alert", ex);
            }
            finally
            {
                try
                {
                    onDismissed();
                }
                catch (Exception ex)
                {
                    Logger.LogError("Failed to complete distraction alert dismissal", ex);
                }

                Interlocked.Exchange(ref _isAlertVisible, 0);
            }
        });

        alertThread.IsBackground = true;
        alertThread.SetApartmentState(ApartmentState.STA);
        alertThread.Start();
        return true;
    }
}