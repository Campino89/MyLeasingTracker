using System.IO;
using System.IO.Compression;
using System.Text.Json;
using Moq;
using NUnit.Framework;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Core.Interfaces;
using MyLeasingTracker.Services.Persistence;

namespace MyLeasingTracker.Tests.Services.Persistence;

[TestFixture]
public class BackupArchiveServiceTests
{
    private string _folder = null!;
    private string _zip = null!;
    private string SettingsPath => Path.Combine(_folder, "settings.json");
    private string ForecastPath => Path.Combine(_folder, "forecast-price.txt");
    private BackupArchiveService _service = null!;
    [SetUp]
    public void Setup()
    {
        _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _zip = Path.Combine(_folder, "export.zip");
        _service = new BackupArchiveService(_folder, new BackupService(Path.Combine(_folder, "backups"), TimeProvider.System));
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new Settings { Annual = 15000 }));
        File.WriteAllText(ForecastPath, "0.15");
    }
    [TearDown] public void Cleanup() => Directory.Delete(_folder, true);
    [Test]
    public void Export_ContainsOnlyAllowedFiles()
    {
        File.WriteAllText(Path.Combine(_folder, "api-usage.json"), "secret");
        File.WriteAllText(Path.Combine(_folder, "tokens.bin"), "secret");
        _service.Export(_zip);
        using var zip = ZipFile.OpenRead(_zip);
        Assert.That(zip.Entries.Select(e => e.FullName), Is.EquivalentTo(new[] { "settings.json", "forecast-price.txt" }));
    }
    [Test]
    public void Export_MissingPrice_ExportsEmptyPrice()
    {
        File.Delete(ForecastPath);
        _service.Export(_zip);
        Assert.That(new BackupArchiveValidator().Read(_zip).Price, Is.Null);
    }
    [Test]
    public void Restore_RestoresBothFilesAndBacksUpCurrentData()
    {
        _service.Export(_zip);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new Settings { Annual = 20000 }));
        File.WriteAllText(ForecastPath, "0.25");
        _service.Restore(_zip);
        Assert.That(JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath))!.Annual, Is.EqualTo(15000));
        Assert.That(File.ReadAllText(ForecastPath), Is.EqualTo("0.15"));
        var backups = new BackupService(Path.Combine(_folder, "backups"), TimeProvider.System);
        Assert.That(JsonSerializer.Deserialize<Settings>(File.ReadAllText(backups.GetBackups(SettingsPath).Single()))!.Annual, Is.EqualTo(20000));
        Assert.That(File.ReadAllText(backups.GetBackups(ForecastPath).Single()), Is.EqualTo("0.25"));
    }
    [Test]
    public void Restore_InvalidArchive_PreservesCurrentFiles()
    {
        File.WriteAllText(_zip, "invalid");
        var original = File.ReadAllText(SettingsPath);
        Assert.Throws<InvalidDataException>(() => _service.Restore(_zip));
        Assert.That(File.ReadAllText(SettingsPath), Is.EqualTo(original));
        Assert.That(File.ReadAllText(ForecastPath), Is.EqualTo("0.15"));
    }
    [Test]
    public void Restore_BackupFailure_PreservesCurrentFiles()
    {
        _service.Export(_zip);
        File.WriteAllText(ForecastPath, "0.25");
        var mock = new Mock<IBackupService>();
        mock.Setup(x => x.CreateBackup(ForecastPath)).Throws(new IOException());
        var service = new BackupArchiveService(_folder, mock.Object);
        Assert.Throws<IOException>(() => service.Restore(_zip));
        Assert.That(File.ReadAllText(ForecastPath), Is.EqualTo("0.25"));
    }
    [Test]
    public void Restore_DoesNotChangeApiUsage()
    {
        var path = Path.Combine(_folder, "api-usage.json");
        _service.Export(_zip);
        File.WriteAllText(path, "current usage");
        _service.Restore(_zip);
        Assert.That(File.ReadAllText(path), Is.EqualTo("current usage"));
    }
}
