namespace MyLeasingTracker.Models;

public sealed record LeasingForecastResult(DateTime End, int RemainingDays,
    double? DailyKm, double? WeeklyKm, double? ForecastKm, double? DifferenceKm, decimal? ExtraCost);
