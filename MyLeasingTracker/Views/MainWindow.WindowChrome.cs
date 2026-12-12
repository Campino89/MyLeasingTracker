using System.Windows;

namespace MyLeasingTracker.Views;

public partial class MainWindow
{
    private void ChromeMinimize_Click(object sender, RoutedEventArgs e)
        => SystemCommands.MinimizeWindow(this);

    private void ChromeMaximize_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void ChromeClose_Click(object sender, RoutedEventArgs e)
        => SystemCommands.CloseWindow(this);
}
