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
    private decimal? _forecastPrice = 0.39m;
    public decimal ToleranceKm { get => _data.ToleranceKm; set => _data.ToleranceKm = value; }
    public decimal RefundKmPrice { get => _data.RefundKmPrice; set => _data.RefundKmPrice = value; }
    public decimal MaxRefundableKm { get => _data.MaxRefundableKm; set => _data.MaxRefundableKm = value; }
    public LeaseSettlementResult? Settlement { get; private set; }
    public string SettlementDisplay => Settlement is null ? "Nicht verfügbar" :
        Settlement.NetCost > 0 ? $"Nachzahlung: {Settlement.AdditionalCost.ToString("C2", CultureInfo.GetCultureInfo("de-DE"))}" :
        Settlement.NetCost < 0 ? $"Erstattung: {Settlement.Refund.ToString("C2", CultureInfo.GetCultureInfo("de-DE"))}" : "Keine Abrechnung (0,00 €)";
    public string SettlementKmDisplay => Settlement is null ? "" : $"Zahlungspflichtig: {Settlement.ChargeableKm:N0} km · Erstattungsfähig: {Settlement.RefundableKm:N0} km";
    public string ForecastPriceInput { get; set; } = "0,39";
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
            _forecastPrice = _forecastRepository.LoadPrice() ?? 0.39m;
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
        _forecastPrice = price ?? 0.39m;
        ForecastPriceInput = _forecastPrice.Value.ToString(CultureInfo.GetCultureInfo("de-DE"));
        Notify(nameof(ForecastPriceInput));
        UpdateForecast();
        Status = "Kilometerpreis gespeichert.";
    }

    private void UpdateForecast()
    {
        _forecastDate = Today;
        Settlement = null;
        try
        {
            var reading = History.OrderByDescending(r => r.Date).FirstOrDefault();
            ForecastReadingDisplay = reading is null ? "Keine Messung vorhanden" : $"Letzte Messung: {reading.Date:dd.MM.yyyy}";
            ForecastDetails = LeasingForecastCalculator.Calculate(Parse(Start), Months, Annual, Initial,
                reading, _forecastDate, _forecastPrice);
            if (ForecastDetails.ForecastKm is double km && _forecastPrice is decimal price)
                Settlement = LeaseSettlementCalculator.Calculate((decimal)Annual * Months / 12m, (decimal)km, ToleranceKm, price, RefundKmPrice, MaxRefundableKm);
            ForecastError = string.Empty;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            ForecastDetails = null;
            ForecastError = ex.Message;
        }
        Notify(nameof(Settlement));
        Notify(nameof(SettlementDisplay));
        Notify(nameof(SettlementKmDisplay));
        Notify(nameof(ForecastDetails));
        Notify(nameof(ForecastReadingDisplay));
        Notify(nameof(ForecastError));
        Notify(nameof(ForecastDifferenceDisplay));
        Notify(nameof(ForecastCostDisplay));
    }
}
