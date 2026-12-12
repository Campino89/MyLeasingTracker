using System.IO;
using NUnit.Framework;
using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Persistence;

namespace MyLeasingTracker.Tests.Services.Persistence;

[TestFixture]
public class MileageCsvServiceTests
{
    private string _folder = null!;
    private string _path = null!;
    private readonly MileageCsvService _service = new();
    private static readonly DateTime Day = new(2026, 12, 12);
    [SetUp]
    public void Setup()
    {
        _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _path = Path.Combine(_folder, "history.csv");
    }
    [TearDown] public void Cleanup() => Directory.Delete(_folder, true);
    private void Write(string rows) => File.WriteAllText(_path, "Datum;Kilometerstand\n" + rows);
    [Test]
    public void Export_UsesGermanFormatAndBom()
    {
        _service.Export(_path, new[] { new Reading(Day, 9288.695) });
        Assert.That(File.ReadAllText(_path), Is.EqualTo("Datum;Kilometerstand\r\n12.12.2026;9288,695\r\n"));
        Assert.That(File.ReadAllBytes(_path).Take(3), Is.EqualTo(new byte[] { 239, 187, 191 }));
    }
    [Test]
    public void ExportImport_RoundTrip()
    {
        var readings = new[] { new Reading(Day, 9288.695), new Reading(Day.AddDays(-1), 9000) };
        _service.Export(_path, readings);
        Assert.That(_service.PreviewImport(_path, Array.Empty<Reading>()).NewReadings, Is.EqualTo(readings));
    }
    [Test]
    public void Import_SkipsExistingAndInternalDuplicates()
    {
        Write("12.12.2026;9000\n12.12.2026;9100\n12.12.2026;9100\n");
        var result = _service.PreviewImport(_path, new[] { new Reading(Day, 9000) });
        Assert.That(result.DuplicateCount, Is.EqualTo(2));
        Assert.That(result.NewReadings, Is.EqualTo(new[] { new Reading(Day, 9100) }));
    }
    [TestCase("31.02.2026;100")]
    [TestCase("12.12.2026;-1")]
    [TestCase("12.12.2026;NaN")]
    [TestCase("12.12.2026;abc")]
    [TestCase("12.12.2026;100;extra")]
    public void Import_InvalidRow_RejectsEntireFile(string row)
    {
        Write("12.12.2026;9000\n" + row);
        Assert.Throws<InvalidDataException>(() => _service.PreviewImport(_path, Array.Empty<Reading>()));
    }
    [Test]
    public void Import_InvalidHeader_Throws()
    {
        File.WriteAllText(_path, "Date,Km\n");
        Assert.Throws<InvalidDataException>(() => _service.PreviewImport(_path, Array.Empty<Reading>()));
    }
    [Test]
    public void Import_EmptyHistory_ReturnsEmpty()
    {
        Write("\n");
        Assert.That(_service.PreviewImport(_path, Array.Empty<Reading>()).NewReadings, Is.Empty);
    }
    [Test]
    public void Export_InvalidReading_PreservesExistingFile()
    {
        File.WriteAllText(_path, "original");
        Assert.Throws<InvalidDataException>(() => _service.Export(_path, new[] { new Reading(Day, -1) }));
        Assert.That(File.ReadAllText(_path), Is.EqualTo("original"));
    }
}
