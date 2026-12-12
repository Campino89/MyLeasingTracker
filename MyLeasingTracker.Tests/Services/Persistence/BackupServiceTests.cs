using System.IO;
using NUnit.Framework;

using MyLeasingTracker.Services.Persistence;

namespace MyLeasingTracker.Tests.Services.Persistence;

[TestFixture]
public class BackupServiceTests
{
    private string _folder = null!;
    private string _backupFolder = null!;
    private string _sourceFile = null!;

    private TestTimeProvider _timeProvider = null!;
    private BackupService _service = null!;

    #region Setup / TearDown

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "MyLeasingTracker.Tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_folder);

        _backupFolder = Path.Combine(
            _folder,
            "backups");

        _sourceFile = Path.Combine(
            _folder,
            "settings.json");

        _timeProvider = new TestTimeProvider(
            new DateTimeOffset(
                2026, 12, 12, 12, 0, 0,
                TimeSpan.Zero));

        _service = new BackupService(
            _backupFolder,
            _timeProvider);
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

    #region Backup Creation

    [Test]
    public void CreateBackup_CreatesBackupFile()
    {
        File.WriteAllText(
            _sourceFile,
            "Testdaten");

        var backup = _service.CreateBackup(
            _sourceFile);

        Assert.That(backup, Is.Not.Null);
        Assert.That(File.Exists(backup), Is.True);
    }

    [Test]
    public void CreateBackup_PreservesContent()
    {
        const string content = """
            {
                "Annual": 15000
            }
            """;

        File.WriteAllText(
            _sourceFile,
            content);

        var backup = _service.CreateBackup(
            _sourceFile);

        Assert.That(
            File.ReadAllText(backup!),
            Is.EqualTo(content));
    }

    [Test]
    public void CreateBackup_DoesNotModifySource()
    {
        File.WriteAllText(
            _sourceFile,
            "Original");

        _service.CreateBackup(_sourceFile);

        Assert.That(
            File.ReadAllText(_sourceFile),
            Is.EqualTo("Original"));
    }

    [Test]
    public void CreateBackup_MissingSource_ReturnsNull()
    {
        var backup = _service.CreateBackup(
            _sourceFile);

        Assert.That(backup, Is.Null);
    }

    [Test]
    public void CreateBackup_UsesTimestamp()
    {
        File.WriteAllText(
            _sourceFile,
            "Test");

        var backup = _service.CreateBackup(
            _sourceFile);

        Assert.That(
            Path.GetFileName(backup),
            Does.StartWith("20261212_120000"));
    }

    [Test]
    public void CreateBackup_SameTimestamp_CreatesUniqueFiles()
    {
        File.WriteAllText(
            _sourceFile,
            "Test");

        var first = _service.CreateBackup(
            _sourceFile);

        var second = _service.CreateBackup(
            _sourceFile);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(File.Exists(first), Is.True);
            Assert.That(File.Exists(second), Is.True);
        });
    }

    #endregion

    #region Backup Listing

    [Test]
    public void GetBackups_WithoutBackups_ReturnsEmpty()
    {
        var backups = _service.GetBackups(
            _sourceFile);

        Assert.That(backups, Is.Empty);
    }

    [Test]
    public void GetBackups_ReturnsNewestFirst()
    {
        File.WriteAllText(
            _sourceFile,
            "Version 1");

        var first = _service.CreateBackup(
            _sourceFile);

        _timeProvider.Advance(
            TimeSpan.FromMinutes(1));

        File.WriteAllText(
            _sourceFile,
            "Version 2");

        var second = _service.CreateBackup(
            _sourceFile);

        var backups = _service.GetBackups(
            _sourceFile);

        Assert.That(
            backups,
            Is.EqualTo(new[] { second, first }));
    }

    #endregion

    #region Backup Rotation

    [Test]
    public void CreateBackup_KeepsMaximumTenBackups()
    {
        for (var i = 0; i < 15; i++)
        {
            File.WriteAllText(
                _sourceFile,
                $"Version {i}");

            _service.CreateBackup(
                _sourceFile);

            _timeProvider.Advance(
                TimeSpan.FromMinutes(1));
        }

        var backups = _service.GetBackups(
            _sourceFile);

        Assert.That(
            backups.Count,
            Is.EqualTo(10));
    }

    [Test]
    public void CreateBackup_RemovesOldestBackup()
    {
        File.WriteAllText(
            _sourceFile,
            "Oldest");

        var oldest = _service.CreateBackup(
            _sourceFile);

        for (var i = 0; i < 10; i++)
        {
            _timeProvider.Advance(
                TimeSpan.FromMinutes(1));

            File.WriteAllText(
                _sourceFile,
                $"Version {i}");

            _service.CreateBackup(
                _sourceFile);
        }

        Assert.That(
            File.Exists(oldest),
            Is.False);
    }

    [Test]
    public void CreateBackup_KeepsNewestBackup()
    {
        for (var i = 0; i < 15; i++)
        {
            File.WriteAllText(
                _sourceFile,
                $"Version {i}");

            _service.CreateBackup(
                _sourceFile);

            _timeProvider.Advance(
                TimeSpan.FromMinutes(1));
        }

        var backups = _service.GetBackups(
            _sourceFile);

        Assert.That(
            File.ReadAllText(backups[0]),
            Is.EqualTo("Version 14"));
    }

    [Test]
    public void CreateBackup_RotationIsIndependentPerSource()
    {
        var forecastFile = Path.Combine(
            _folder,
            "forecast-price.txt");

        File.WriteAllText(
            forecastFile,
            "0.15");

        var forecastBackup =
            _service.CreateBackup(forecastFile);

        for (var i = 0; i < 15; i++)
        {
            File.WriteAllText(
                _sourceFile,
                $"Version {i}");

            _service.CreateBackup(
                _sourceFile);

            _timeProvider.Advance(
                TimeSpan.FromMinutes(1));
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                _service.GetBackups(_sourceFile).Count,
                Is.EqualTo(10));

            Assert.That(
                _service.GetBackups(forecastFile).Count,
                Is.EqualTo(1));

            Assert.That(
                File.Exists(forecastBackup),
                Is.True);
        });
    }

    #endregion

    #region Configuration

    [Test]
    public void Constructor_CustomLimit_IsRespected()
    {
        var service = new BackupService(
            _backupFolder,
            _timeProvider,
            maxBackups: 3);

        for (var i = 0; i < 5; i++)
        {
            File.WriteAllText(
                _sourceFile,
                $"Version {i}");

            service.CreateBackup(
                _sourceFile);

            _timeProvider.Advance(
                TimeSpan.FromMinutes(1));
        }

        Assert.That(
            service.GetBackups(_sourceFile).Count,
            Is.EqualTo(3));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_InvalidLimit_Throws(
        int maxBackups)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BackupService(
                _backupFolder,
                _timeProvider,
                maxBackups));
    }

    #endregion

    #region Test Infrastructure

    private sealed class TestTimeProvider(
        DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
        }

        public void Advance(TimeSpan duration)
        {
            _utcNow = _utcNow.Add(duration);
        }

        public override TimeZoneInfo LocalTimeZone
            => TimeZoneInfo.Utc;
    }

    #endregion
}