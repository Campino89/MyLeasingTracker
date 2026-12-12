using System.Windows;
using System.Windows.Controls;

namespace MyLeasingTracker.Views;

public partial class MainWindow
{
    private void CompactExit_Click(object sender, RoutedEventArgs e) => Close();
    private void CompactLease_Click(object sender, RoutedEventArgs e) => OpenCompactSettings(CompactLeaseTab);
    private void CompactTesla_Click(object sender, RoutedEventArgs e) => OpenCompactSettings(CompactTeslaTab);
    private void CompactUsage_Click(object sender, RoutedEventArgs e) => OpenCompactSettings(CompactUsageTab);

    private void OpenCompactSettings(TabItem tab)
    {
        CompactTabs.SelectedItem = CompactSettingsTab;
        CompactSettingsTabs.SelectedItem = tab;
    }
}
