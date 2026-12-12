using System.IO;
using NUnit.Framework;

using MyLeasingTracker.Services.Persistence;

namespace MyLeasingTracker.Tests.Services.Persistence;

[TestFixture]
public class AtomicFileWriterTests
{
    private string _folder = null!;
    private string _filePath = null!;

    #region Setup / TearDown

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(
            Path.GetTempPath(),
            "MyLeasingTracker.Tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_folder);

        _filePath = Path.Combine(
            _folder,
            "settings.json");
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

    #region File Creation

    [Test]
    public void WriteAllText_CreatesNewFile()
    {
        const string content = """
            {
                "Annual": 15000
            }
            """;

        AtomicFileWriter.WriteAllText(
            _filePath,
            content);

        Assert.That(
            File.Exists(_filePath),
            Is.True);

        Assert.That(
            File.ReadAllText(_filePath),
            Is.EqualTo(content));
    }

    [Test]
    public void WriteAllText_CreatesMissingDirectory()
    {
        var path = Path.Combine(
            _folder,
            "subfolder",
            "settings.json");

        AtomicFileWriter.WriteAllText(
            path,
            "Test");

        Assert.That(
            File.Exists(path),
            Is.True);
    }

    #endregion

    #region File Replacement

    [Test]
    public void WriteAllText_ReplacesExistingFile()
    {
        File.WriteAllText(
            _filePath,
            "Alter Inhalt");

        AtomicFileWriter.WriteAllText(
            _filePath,
            "Neuer Inhalt");

        Assert.That(
            File.ReadAllText(_filePath),
            Is.EqualTo("Neuer Inhalt"));
    }

    [Test]
    public void WriteAllText_MultipleWrites_PersistsLatestContent()
    {
        AtomicFileWriter.WriteAllText(
            _filePath,
            "Version 1");

        AtomicFileWriter.WriteAllText(
            _filePath,
            "Version 2");

        AtomicFileWriter.WriteAllText(
            _filePath,
            "Version 3");

        Assert.That(
            File.ReadAllText(_filePath),
            Is.EqualTo("Version 3"));
    }

    [Test]
    public void WriteAllText_ShorterContent_RemovesOldContent()
    {
        AtomicFileWriter.WriteAllText(
            _filePath,
            "Ein sehr langer Inhalt");

        AtomicFileWriter.WriteAllText(
            _filePath,
            "Kurz");

        Assert.That(
            File.ReadAllText(_filePath),
            Is.EqualTo("Kurz"));
    }

    #endregion

    #region Content

    [Test]
    public void WriteAllText_SupportsEmptyContent()
    {
        AtomicFileWriter.WriteAllText(
            _filePath,
            string.Empty);

        Assert.That(
            File.ReadAllText(_filePath),
            Is.Empty);
    }

    [Test]
    public void WriteAllText_PreservesUnicodeCharacters()
    {
        const string content =
            "ÄÖÜ äöü ß €";

        AtomicFileWriter.WriteAllText(
            _filePath,
            content);

        Assert.That(
            File.ReadAllText(_filePath),
            Is.EqualTo(content));
    }

    #endregion

    #region Temporary Files

    [Test]
    public void WriteAllText_DoesNotLeaveTemporaryFiles()
    {
        AtomicFileWriter.WriteAllText(
            _filePath,
            "Test");

        var temporaryFiles = Directory.GetFiles(
            _folder,
            "*.tmp");

        Assert.That(
            temporaryFiles,
            Is.Empty);
    }

    #endregion

    #region Error Handling

    [TestCase("")]
    [TestCase(" ")]
    public void WriteAllText_InvalidPath_Throws(
        string path)
    {
        Assert.Throws<ArgumentException>(() =>
            AtomicFileWriter.WriteAllText(
                path,
                "Test"));
    }

    [Test]
    public void WriteAllText_NullContent_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            AtomicFileWriter.WriteAllText(
                _filePath,
                null!));
    }

    [Test]
    [Platform("Win")]
    public void WriteAllText_LockedFile_PreservesOriginal()
    {
        File.WriteAllText(
            _filePath,
            "Original");

        using (var stream = new FileStream(
                   _filePath,
                   FileMode.Open,
                   FileAccess.ReadWrite,
                   FileShare.None))
        {
            Assert.Throws(
                Is.TypeOf<IOException>()
                    .Or.TypeOf<UnauthorizedAccessException>(),
                () => AtomicFileWriter.WriteAllText(
                    _filePath,
                    "Neue Daten"));
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                File.ReadAllText(_filePath),
                Is.EqualTo("Original"));

            Assert.That(
                Directory.GetFiles(_folder, "*.tmp"),
                Is.Empty);
        });
    }

    #endregion
}