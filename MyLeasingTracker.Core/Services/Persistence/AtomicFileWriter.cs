using System.Text;

namespace MyLeasingTracker.Services.Persistence;

public static class AtomicFileWriter
{
    public static void WriteAllText(
        string path,
        string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(content);

        var fullPath = Path.GetFullPath(path);

        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException(
                "Das Zielverzeichnis konnte nicht ermittelt werden.");

        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(
            directory,
            $"{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            WriteTemporaryFile(
                temporaryPath,
                content);

            File.Move(
                temporaryPath,
                fullPath,
                overwrite: true);
        }
        finally
        {
            DeleteTemporaryFile(temporaryPath);
        }
    }

    private static void WriteTemporaryFile(
        string path,
        string content)
    {
        using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None);

        var bytes = Encoding.UTF8.GetBytes(content);

        stream.Write(bytes);

        stream.Flush(flushToDisk: true);
    }

    private static void DeleteTemporaryFile(
        string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Der ursprüngliche Schreibfehler
            // darf nicht überschrieben werden.
        }
        catch (UnauthorizedAccessException)
        {
            // Temporäre Datei konnte nicht
            // entfernt werden.
        }
    }
}