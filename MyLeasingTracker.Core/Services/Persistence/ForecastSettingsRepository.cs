using System.Globalization;

using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.Services.Persistence;

public sealed class ForecastSettingsRepository(
    string folder) : IForecastSettingsRepository
{
    private string FilePath =>
        Path.Combine(folder, "forecast-price.txt");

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

        AtomicFileWriter.WriteAllText(
            FilePath,
            content);
    }
}