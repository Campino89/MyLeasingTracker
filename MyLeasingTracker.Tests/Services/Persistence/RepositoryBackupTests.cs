using System.IO;
using System.Text.Json;

using Moq;
using NUnit.Framework;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Core.Interfaces;
using MyLeasingTracker.Services.Persistence;

namespace MyLeasingTracker.Tests.Services.Persistence;

[TestFixture]
public class RepositoryBackupTests
{
    private string _folder = null!;
    private string _settingsPath = null!;
    private string _forecastPath = null!;

    private Mock<IBackupService> _backupService = null!;

    #region Setup / TearDown

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "MyLeasingTracker.Tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_folder);

        _settingsPath = Path.Combine(
            _folder,
            "settings.json");

        _forecastPath = Path.Combine(
            _folder,
            "forecast-price.txt");

        _backupService = new Mock<IBackupService>();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(
                _folder,
                recursive: true);
        }
    }

    #endregion

    #region Settings Repository

    [Test]
    public void SaveSettings_RequestsBackup()
    {
        var repository = new SettingsRepository(
            _folder,
            _backupService.Object);

        repository.Save(new Settings());

        _backupService.Verify(
            x => x.CreateBackup(_settingsPath),
            Times.Once);
    }

    [Test]
    public void SaveSettings_CreatesBackupBeforeOverwrite()
    {
        var repository = new SettingsRepository(
            _folder,
            _backupService.Object);

        repository.Save(new Settings
        {
            Annual = 15000
        });

        _backupService
            .Setup(x => x.CreateBackup(_settingsPath))
            .Callback(() =>
            {
                var oldSettings =
                    JsonSerializer.Deserialize<Settings>(
                        File.ReadAllText(_settingsPath));

                Assert.That(
                    oldSettings!.Annual,
                    Is.EqualTo(15000));
            })
            .Returns("backup.bak");

        repository.Save(new Settings
        {
            Annual = 20000
        });

        Assert.That(
            repository.Load().Annual,
            Is.EqualTo(20000));
    }

    [Test]
    public void SaveSettings_BackupFails_PreservesOriginal()
    {
        var repository = new SettingsRepository(
            _folder,
            _backupService.Object);

        repository.Save(new Settings
        {
            Annual = 15000
        });

        _backupService
            .Setup(x => x.CreateBackup(_settingsPath))
            .Throws(new IOException(
                "Backup fehlgeschlagen"));

        Assert.Throws<IOException>(() =>
            repository.Save(new Settings
            {
                Annual = 20000
            }));

        Assert.That(
            repository.Load().Annual,
            Is.EqualTo(15000));
    }

    [Test]
    public void SaveSettings_Null_DoesNotRequestBackup()
    {
        var repository = new SettingsRepository(
            _folder,
            _backupService.Object);

        Assert.Throws<ArgumentNullException>(() =>
            repository.Save(null!));

        _backupService.Verify(
            x => x.CreateBackup(It.IsAny<string>()),
            Times.Never);
    }

    #endregion

    #region Forecast Repository

    [Test]
    public void SaveForecastPrice_RequestsBackup()
    {
        var repository =
            new ForecastSettingsRepository(
                _folder,
                _backupService.Object);

        repository.SavePrice(0.15m);

        _backupService.Verify(
            x => x.CreateBackup(_forecastPath),
            Times.Once);
    }

    [Test]
    public void SaveForecastPrice_CreatesBackupBeforeOverwrite()
    {
        var repository =
            new ForecastSettingsRepository(
                _folder,
                _backupService.Object);

        repository.SavePrice(0.15m);

        _backupService
            .Setup(x => x.CreateBackup(_forecastPath))
            .Callback(() =>
            {
                Assert.That(
                    File.ReadAllText(_forecastPath),
                    Is.EqualTo("0.15"));
            })
            .Returns("backup.bak");

        repository.SavePrice(0.20m);

        Assert.That(
            repository.LoadPrice(),
            Is.EqualTo(0.20m));
    }

    [Test]
    public void SaveForecastPrice_BackupFails_PreservesOriginal()
    {
        var repository =
            new ForecastSettingsRepository(
                _folder,
                _backupService.Object);

        repository.SavePrice(0.15m);

        _backupService
            .Setup(x => x.CreateBackup(_forecastPath))
            .Throws(new IOException(
                "Backup fehlgeschlagen"));

        Assert.Throws<IOException>(() =>
            repository.SavePrice(0.20m));

        Assert.That(
            repository.LoadPrice(),
            Is.EqualTo(0.15m));
    }

    [Test]
    public void SaveForecastPrice_InvalidPrice_DoesNotRequestBackup()
    {
        var repository =
            new ForecastSettingsRepository(
                _folder,
                _backupService.Object);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            repository.SavePrice(-0.15m));

        _backupService.Verify(
            x => x.CreateBackup(It.IsAny<string>()),
            Times.Never);
    }

    #endregion

    #region Integration Tests

    [Test]
    public void SaveSettings_RealBackup_PreservesPreviousVersion()
    {
        var backupService = new BackupService(
            Path.Combine(_folder, "backups"),
            TimeProvider.System);

        var repository = new SettingsRepository(
            _folder,
            backupService);

        repository.Save(new Settings
        {
            Annual = 15000
        });

        repository.Save(new Settings
        {
            Annual = 20000
        });

        var backups =
            backupService.GetBackups(_settingsPath);

        Assert.That(backups.Count, Is.EqualTo(1));

        var oldSettings =
            JsonSerializer.Deserialize<Settings>(
                File.ReadAllText(backups[0]));

        Assert.That(
            oldSettings!.Annual,
            Is.EqualTo(15000));

        Assert.That(
            repository.Load().Annual,
            Is.EqualTo(20000));
    }

    [Test]
    public void SaveForecastPrice_RealBackup_PreservesPreviousVersion()
    {
        var backupService = new BackupService(
            Path.Combine(_folder, "backups"),
            TimeProvider.System);

        var repository =
            new ForecastSettingsRepository(
                _folder,
                backupService);

        repository.SavePrice(0.15m);
        repository.SavePrice(0.20m);

        var backups =
            backupService.GetBackups(_forecastPath);

        Assert.That(backups.Count, Is.EqualTo(1));

        Assert.That(
            File.ReadAllText(backups[0]),
            Is.EqualTo("0.15"));

        Assert.That(
            repository.LoadPrice(),
            Is.EqualTo(0.20m));
    }

    #endregion
}