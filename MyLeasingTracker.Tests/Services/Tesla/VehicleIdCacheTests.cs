
using System.IO;
using NUnit.Framework;

using MyLeasingTracker.Services.Tesla;

namespace MyLeasingTracker.Tests.Services.Tesla;

[TestFixture]
public class VehicleIdCacheTests
{
    private string _folder = null!;
    private VehicleIdCache _cache = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "MyLeasingTracker.Tests",
            Guid.NewGuid().ToString());

        _cache = new VehicleIdCache(_folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    #region Load

    [Test]
    public void Load_KeineDateiVorhanden_LiefertNull()
    {
        Assert.That(_cache.Load(), Is.Null);
    }

    [Test]
    public void Load_GespeicherteFahrzeugId_LiefertFahrzeugId()
    {
        _cache.Save("123456789");

        Assert.That(
            _cache.Load(),
            Is.EqualTo("123456789"));
    }

    [Test]
    public void Load_NachNeustart_LiefertGespeicherteFahrzeugId()
    {
        _cache.Save("123456789");

        var newCache = new VehicleIdCache(_folder);

        Assert.That(
            newCache.Load(),
            Is.EqualTo("123456789"));
    }

    [Test]
    public void Load_LeereDatei_LiefertNull()
    {
        Directory.CreateDirectory(_folder);

        File.WriteAllText(
            Path.Combine(_folder, "vehicle-id.txt"),
            string.Empty);

        Assert.That(_cache.Load(), Is.Null);
    }

    [Test]
    public void Load_DateiEnthaeltLeerzeichen_LiefertNull()
    {
        Directory.CreateDirectory(_folder);

        File.WriteAllText(
            Path.Combine(_folder, "vehicle-id.txt"),
            "   ");

        Assert.That(_cache.Load(), Is.Null);
    }

    #endregion

    #region Save

    [Test]
    public void Save_FahrzeugId_WirdPersistiert()
    {
        _cache.Save("123456789");

        var path = Path.Combine(
            _folder,
            "vehicle-id.txt");

        Assert.That(File.Exists(path), Is.True);

        Assert.That(
            File.ReadAllText(path),
            Is.EqualTo("123456789"));
    }

    [Test]
    public void Save_NeueFahrzeugId_UeberschreibtAlteFahrzeugId()
    {
        _cache.Save("123456789");
        _cache.Save("987654321");

        Assert.That(
            _cache.Load(),
            Is.EqualTo("987654321"));
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase(null)]
    public void Save_UngueltigeFahrzeugId_WirftException(
        string? vehicleId)
    {
        Assert.Throws<ArgumentException>(
            () => _cache.Save(vehicleId!));
    }

    [Test]
    public void Save_FahrzeugIdMitLeerzeichen_WirdBereinigt()
    {
        _cache.Save(" 123456789 ");

        Assert.That(
            _cache.Load(),
            Is.EqualTo("123456789"));
    }

    [Test]
    public void Save_UngueltigeFahrzeugId_BestehenderCacheBleibtErhalten()
    {
        _cache.Save("123456789");

        Assert.Throws<ArgumentException>(
            () => _cache.Save(" "));

        Assert.That(
            _cache.Load(),
            Is.EqualTo("123456789"));
    }

    #endregion

    #region Clear

    [Test]
    public void Clear_VorhandenerCache_WirdGeloescht()
    {
        _cache.Save("123456789");

        _cache.Clear();

        Assert.That(_cache.Load(), Is.Null);
    }

    [Test]
    public void Clear_KeinCacheVorhanden_WirftKeineException()
    {
        Assert.DoesNotThrow(() => _cache.Clear());
    }

    [Test]
    public void Clear_NachNeustart_CacheBleibtGeloescht()
    {
        _cache.Save("123456789");
        _cache.Clear();

        var newCache = new VehicleIdCache(_folder);

        Assert.That(newCache.Load(), Is.Null);
    }

    #endregion
}
