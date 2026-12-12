using System.IO;
using System.Windows;
using MyLeasingTracker.Infrastructure;
using MyLeasingTracker.Services.Persistence;
using MyLeasingTracker.Services.Tesla;
using MyLeasingTracker.ViewModels;
using MyLeasingTracker.Views;

namespace MyLeasingTracker;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyLeasingTracker");
        var credentials = new WindowsCredentialStore(folder);
        var client = new TeslaClient(folder, credentials);
        MainWindow = new MainWindow(new TrackerViewModel(client, new SettingsRepository(folder), new ForecastSettingsRepository(folder), TimeProvider.System));
        MainWindow.Show();
    }
}
