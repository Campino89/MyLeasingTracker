namespace MyLeasingTracker.Core.Interfaces;
public interface IForecastSettingsRepository
{
    decimal? LoadPrice();
    void SavePrice(decimal? price);
}
