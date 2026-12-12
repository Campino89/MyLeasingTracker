using System;

namespace MyLeasingTracker.Configuration;

public sealed class ApiUsageSettings
{
    public decimal EstimatedPricePerRequest { get; init; } = 0.002m;
    public decimal MonthlyCredit { get; init; } = 10m;
    public decimal MaxMonthlyNetCost { get; init; } = 0m;

    public int MaxRequestsPerDay { get; init; } = 50;

    public int MaxRequestsPerMonth { get; init; } = 1000;

    public TimeSpan MinimumRefreshInterval { get; init; }
        = TimeSpan.FromMinutes(3);
}
