namespace MyLeasingTracker;

public sealed record LeasingForecastResult(DateTime End, int RemainingDays,
    double? DailyKm, double? WeeklyKm, double? ForecastKm, double? DifferenceKm, decimal? ExtraCost);

public static class LeasingForecastCalculator
{
    public static LeasingForecastResult Calculate(DateTime start, int months, double annual,
        double initial, Reading? reading, DateTime today, decimal? pricePerKm)
    {
        if (months <= 0 || !double.IsFinite(annual) || annual <= 0 ||
            !double.IsFinite(initial) || initial < 0 || pricePerKm is < 0)
            throw new ArgumentException("Ungültige Vertragsdaten oder Kilometerpreis.");
        start = start.Date;
        today = today.Date;
        var end = start.AddMonths(months);
        var days = Math.Max(0, (end - (today < start ? start : today)).Days);
        if (reading is null || reading.Date.Date < start || reading.Date.Date > today ||
            !double.IsFinite(reading.Km) || reading.Km < initial)
            return new(end, days, null, null, null, null, null);
        var budget = annual * months / 12.0;
        var used = reading.Km - initial;
        var elapsed = (reading.Date.Date - start).Days;
        double? daily = days > 0 ? Math.Max(0, budget - used) / days : null;
        double? forecast = elapsed > 0 ? used * (end - start).Days / elapsed : null;
        if (reading.Date.Date == end) forecast = used;
        if (reading.Date.Date > end) forecast = null;
        double? difference = forecast - budget;
        decimal? cost = difference is double delta ?
            delta <= 0 ? 0m : pricePerKm is decimal price ? (decimal)delta * price : null : null;
        return new(end, days, daily, daily * 7, forecast, difference, cost);
    }
}
