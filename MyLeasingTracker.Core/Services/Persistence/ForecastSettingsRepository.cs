using System.Globalization;
using MyLeasingTracker.Core.Interfaces;
namespace MyLeasingTracker.Services.Persistence;
public sealed class ForecastSettingsRepository(string folder) : IForecastSettingsRepository
{
    private string FilePath => Path.Combine(folder, "forecast-price.txt");
    public decimal? LoadPrice() => File.Exists(FilePath) && decimal.TryParse(File.ReadAllText(FilePath), NumberStyles.Number, CultureInfo.InvariantCulture, out var price) && price >= 0 ? price : null;
    public void SavePrice(decimal? price)
    {
        if (price is < 0) throw new ArgumentOutOfRangeException(nameof(price));
        Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, price?.ToString(CultureInfo.InvariantCulture) ?? "");
    }
}
