using System.IO;
using System.Net.Http;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.ApiUsage;
using System.Windows;

using MyLeasingTracker.Infrastructure;
using MyLeasingTracker.Services.Persistence;
using MyLeasingTracker.Services.Tesla;
using MyLeasingTracker.ViewModels;
using MyLeasingTracker.Views;

namespace MyLeasingTracker;

public partial class App : Application
{
    protected override void OnStartup(
        StartupEventArgs e)
    {
        base.OnStartup(e);

        var folder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "MyLeasingTracker");

        var timeProvider = TimeProvider.System;

        var credentials =
            new WindowsCredentialStore(folder);

        ApiUsageSettings usageSettings;
        try { usageSettings = new ApiCostSettingsStore(folder).Load(); }
        catch (Exception ex)
        {
            MessageBox.Show("API-Kosteneinstellungen konnten nicht geladen werden. Die Anwendung wird aus Sicherheitsgründen beendet.\n" + ex.Message);
            Shutdown();
            return;
        }
        var client = new TeslaClient(folder, new HttpClient { Timeout = TimeSpan.FromSeconds(30) }, usageSettings, timeProvider, credentials);

        var backupService = new BackupService(
            Path.Combine(folder, "backups"),
            timeProvider,
            maxBackups: 10);

        var settingsRepository =
            new SettingsRepository(
                folder,
                backupService);

        var forecastRepository =
            new ForecastSettingsRepository(
                folder,
                backupService);

        TrackerViewModel CreateViewModel() => new TrackerViewModel(
            client,
            settingsRepository,
            forecastRepository,
            timeProvider);

        var archiveService = new BackupArchiveService(folder, backupService);

        MainWindow = new MainWindow(CreateViewModel(), archiveService,
            CreateViewModel, Path.Combine(folder, "backups"));

        MainWindow.Show();
    }
}