using System.Globalization;
using System.IO;
using System.Windows.Input;

using MyLeasingTracker.Commands;
using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Leasing;

namespace MyLeasingTracker.ViewModels;

public partial class TrackerViewModel
{
    private DateTime _forecastDate;
    private decimal? _forecastPrice;
    public string ForecastPriceInput { get; set; } = string.Empty;
    public ICommand SaveForecastPriceCommand { get; private set; } = null!;
    public LeasingForecastResult? ForecastDetails { get; private set; }
    public string ForecastReadingDisplay { get; private set; } = "Keine Messung vorhanden";
    public string ForecastError { get; private set; } = string.Empty;
    public string ForecastDifferenceDisplay => ForecastDetails?.DifferenceKm is double delta
        ? $"{Math.Abs(delta):N0} km {(delta > 0 ? "Mehrkilometer" : "Minderkilometer")}" : "Nicht verfügbar";
    public string ForecastCostDisplay => ForecastDetails?.ExtraCost is decimal cost
        ? cost.ToString("C2", CultureInfo.GetCultureInfo("de-DE")) : "Nicht verfügbar";

    private void InitializeForecast()
    {
        SaveForecastPriceCommand = new ActionCommand(() => Run(SaveForecastPrice), () => !_syncing);
        try
        {
            _forecastPrice = _forecastRepository.LoadPrice();
            if (_forecastPrice is decimal price)
                ForecastPriceInput = price.ToString(CultureInfo.GetCultureInfo("de-DE"));
        }
        catch (IOException) { Status = "Kilometerpreis konnte nicht geladen werden."; }
        catch (UnauthorizedAccessException) { Status = "Kilometerpreis konnte nicht geladen werden."; }
    }

    private void SaveForecastPrice()
    {
        decimal? price = null;
        if (!string.IsNullOrWhiteSpace(ForecastPriceInput))
        {
            if (!decimal.TryParse(ForecastPriceInput, NumberStyles.AllowDecimalPoint,
                CultureInfo.GetCultureInfo("de-DE"), out var parsed) || parsed < 0)
                throw new ArgumentException("Bitte einen gültigen Preis in Euro eingeben (z. B. 0,15).");
            price = parsed;
        }
        _forecastRepository.SavePrice(price);
        _forecastPrice = price;
        UpdateForecast();
        Status = "Kilometerpreis gespeichert.";
    }

    private void UpdateForecast()
    {
        _forecastDate = Today;
        try
        {
            var reading = History.OrderByDescending(r => r.Date).FirstOrDefault();
            ForecastReadingDisplay = reading is null ? "Keine Messung vorhanden" : $"Letzte Messung: {reading.Date:dd.MM.yyyy}";
            ForecastDetails = LeasingForecastCalculator.Calculate(Parse(Start), Months, Annual, Initial,
                reading, _forecastDate, _forecastPrice);
            ForecastError = string.Empty;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            ForecastDetails = null;
            ForecastError = ex.Message;
        }
        Notify(nameof(ForecastDetails));
        Notify(nameof(ForecastReadingDisplay));
        Notify(nameof(ForecastError));
        Notify(nameof(ForecastDifferenceDisplay));
        Notify(nameof(ForecastCostDisplay));
    }
}
