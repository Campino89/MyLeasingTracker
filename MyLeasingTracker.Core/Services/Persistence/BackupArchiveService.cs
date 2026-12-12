using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.Services.Persistence;

public sealed class BackupArchiveService(string folder, IBackupService backups) : IBackupArchiveService
{
    private static readonly object Gate = new();
    private readonly BackupArchiveValidator _validator = new();
    private string SettingsPath => Path.Combine(folder, BackupArchiveValidator.SettingsName);
    private string ForecastPath => Path.Combine(folder, BackupArchiveValidator.ForecastName);

    public void Export(string archivePath)
    {
        lock (Gate)
        {
            var target = Path.GetFullPath(archivePath);
            if (!string.Equals(Path.GetExtension(target), ".zip", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("ZIP-Datei erforderlich.", nameof(archivePath));
            var settings = File.ReadAllText(SettingsPath);
            var forecast = File.Exists(ForecastPath) ? File.ReadAllText(ForecastPath) : "";
            _validator.ValidateSettings(settings);
            _validator.ValidatePrice(forecast);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
                {
                    WriteEntry(zip, BackupArchiveValidator.SettingsName, settings);
                    WriteEntry(zip, BackupArchiveValidator.ForecastName, forecast);
                }
                _validator.Read(temp);
                File.Move(temp, target, true);
            }
            finally { File.Delete(temp); }
        }
    }

    public void Restore(string archivePath)
    {
        lock (Gate)
        {
            var (settings, price) = _validator.Read(archivePath);
            var oldSettings = File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : null;
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            var forecast = price?.ToString(CultureInfo.InvariantCulture) ?? "";
            backups.CreateBackup(SettingsPath);
            backups.CreateBackup(ForecastPath);
            AtomicFileWriter.WriteAllText(SettingsPath, json);
            try { AtomicFileWriter.WriteAllText(ForecastPath, forecast); }
            catch (Exception writeError)
            {
                try { RestoreOriginal(SettingsPath, oldSettings); }
                catch (Exception rollbackError) { throw new AggregateException("Wiederherstellung und Rollback fehlgeschlagen. Automatische Sicherungen prüfen.", writeError, rollbackError); }
                throw;
            }
        }
    }

    private static void RestoreOriginal(string path, string? content)
    {
        if (content is null) File.Delete(path);
        else AtomicFileWriter.WriteAllText(path, content);
    }

    private static void WriteEntry(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(content);
    }
}
