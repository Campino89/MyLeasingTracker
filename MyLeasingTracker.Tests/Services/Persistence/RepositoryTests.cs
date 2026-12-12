using System.IO;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Persistence;
using NUnit.Framework;
namespace MyLeasingTracker.Tests.Services.Persistence;
public class RepositoryTests
{
    private string _folder = null!;
    [SetUp] public void Setup() => _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    [TearDown] public void Cleanup() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }
    [Test] public void MissingSettings_ReturnDefaults() => Assert.That(new SettingsRepository(_folder).Load().Annual, Is.EqualTo(new Settings().Annual));
    [Test] public void Settings_RoundTrip()
    {
        var repo = new SettingsRepository(_folder);
        repo.Save(new Settings { Annual = 15000, History = new() { new Reading(new DateTime(2026, 12, 12), 9000) } });
        var loaded = repo.Load();
        Assert.That(loaded.Annual, Is.EqualTo(15000));
        Assert.That(loaded.History.Single().Km, Is.EqualTo(9000));
    }
    [Test] public void InvalidJson_Throws()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "settings.json"), "invalid");
        Assert.Throws<System.Text.Json.JsonException>(() => new SettingsRepository(_folder).Load());
    }
    [Test] public void MissingPrice_ReturnsNull() => Assert.That(new ForecastSettingsRepository(_folder).LoadPrice(), Is.Null);
    [Test] public void Price_RoundTripAndClear()
    {
        var repo = new ForecastSettingsRepository(_folder);
        repo.SavePrice(0.15m);
        Assert.That(repo.LoadPrice(), Is.EqualTo(0.15m));
        repo.SavePrice(null);
        Assert.That(repo.LoadPrice(), Is.Null);
    }
    [Test] public void NegativePrice_Throws() => Assert.Throws<ArgumentOutOfRangeException>(() => new ForecastSettingsRepository(_folder).SavePrice(-1m));
}
