using System.IO;
using System.IO.Compression;
using System.Text.Json;
using NUnit.Framework;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.Persistence;

namespace MyLeasingTracker.Tests.Services.Persistence;

[TestFixture]
public class BackupArchiveValidatorTests
{
    private readonly BackupArchiveValidator _validator = new();
    [TestCase("{}")]
    [TestCase("null")]
    public void ValidateSettings_Incomplete_Throws(string json) => Assert.Throws<InvalidDataException>(() => _validator.ValidateSettings(json));
    [Test]
    public void ValidateSettings_InvalidAnnual_Throws() => Assert.Throws<InvalidDataException>(() => _validator.ValidateSettings(JsonSerializer.Serialize(new Settings { Annual = -1 })));
    [TestCase("-0.15")]
    [TestCase("invalid")]
    public void ValidatePrice_Invalid_Throws(string value) => Assert.Throws<InvalidDataException>(() => _validator.ValidatePrice(value));
    [Test]
    public void ValidatePrice_Valid_ReturnsPrice() => Assert.That(_validator.ValidatePrice("0.15"), Is.EqualTo(0.15m));
    [TestCase("../settings.json")]
    [TestCase("tokens.bin")]
    [TestCase("forecast-price.txt")]
    public void Read_UnexpectedOrDuplicateEntry_Throws(string name)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                zip.CreateEntry(name);
                zip.CreateEntry("forecast-price.txt");
            }
            Assert.Throws<InvalidDataException>(() => _validator.Read(path));
        }
        finally { File.Delete(path); }
    }
}
