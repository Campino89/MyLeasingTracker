using MyLeasingTracker.Configuration;

namespace MyLeasingTracker.Services.ApiUsage;

public sealed record ApiCostEstimate(decimal GrossCost, decimal CreditUsed, decimal RemainingCredit, decimal NetCost);

public static class ApiCostCalculator
{
    public static ApiCostEstimate Calculate(long requests, ApiUsageSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentOutOfRangeException.ThrowIfNegative(requests);
        ArgumentOutOfRangeException.ThrowIfNegative(settings.EstimatedPricePerRequest);
        ArgumentOutOfRangeException.ThrowIfNegative(settings.MonthlyCredit);
        ArgumentOutOfRangeException.ThrowIfNegative(settings.MaxMonthlyNetCost);
        var gross = requests * settings.EstimatedPricePerRequest;
        var credit = Math.Min(gross, settings.MonthlyCredit);
        return new(gross, credit, settings.MonthlyCredit - credit, gross - credit);
    }
}
