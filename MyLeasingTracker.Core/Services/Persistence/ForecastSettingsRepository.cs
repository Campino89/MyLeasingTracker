using System.Globalization;

using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.Services.Persistence;

public sealed class ForecastSettingsRepository
    : IForecastSettingsRepository
{
    private readonly string _folder;
    private readonly IBackupService _backupService;

    private string FilePath =>
        Path.Combine(_folder, "forecast-price.txt");

    public ForecastSettingsRepository(string folder)
        : this(
            folder,
            new BackupService(
                Path.Combine(folder, "backups"),
                TimeProvider.System))
    {
    }

    public ForecastSettingsRepository(
        string folder,
        IBackupService backupService)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(backupService);

        _folder = folder;
        _backupService = backupService;
    }

    public decimal? LoadPrice()
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        var content = File.ReadAllText(FilePath);

        if (decimal.TryParse(
                content,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var price) &&
            price >= 0)
        {
            return price;
        }

        return null;
    }

    public void SavePrice(decimal? price)
    {
        if (price is < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(price));
        }

        var content = price?.ToString(
            CultureInfo.InvariantCulture)
            ?? string.Empty;

        _backupService.CreateBackup(FilePath);

        AtomicFileWriter.WriteAllText(
            FilePath,
            content);
    }
}