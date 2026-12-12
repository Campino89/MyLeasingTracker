using System.Text.Json;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.Services.Persistence;

public sealed class SettingsRepository : ISettingsRepository
{
    private readonly string _folder;
    private readonly IBackupService _backupService;

    private string FilePath =>
        Path.Combine(_folder, "settings.json");

    private static readonly JsonSerializerOptions SerializerOptions =
        new()
        {
            WriteIndented = true
        };

    public SettingsRepository(string folder)
        : this(
            folder,
            new BackupService(
                Path.Combine(folder, "backups"),
                TimeProvider.System))
    {
    }

    public SettingsRepository(
        string folder,
        IBackupService backupService)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(backupService);

        _folder = folder;
        _backupService = backupService;
    }

    public Settings Load()
    {
        if (!File.Exists(FilePath))
        {
            return new Settings();
        }

        return JsonSerializer.Deserialize<Settings>(
            File.ReadAllText(FilePath))
            ?? new Settings();
    }

    public void Save(Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.ToleranceKm < 0 || settings.RefundKmPrice < 0 || settings.MaxRefundableKm < 0)
            throw new ArgumentException("Abrechnungsparameter dürfen nicht negativ sein.");

        var json = JsonSerializer.Serialize(
            settings,
            SerializerOptions);

        _backupService.CreateBackup(FilePath);

        AtomicFileWriter.WriteAllText(
            FilePath,
            json);
    }
}