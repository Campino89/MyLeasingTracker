using System;

namespace MyLeasingTracker;

public sealed class ApiUsageSettings
{
    public int MaxRequestsPerDay { get; init; } = 50;

    public int MaxRequestsPerMonth { get; init; } = 1000;

    public TimeSpan MinimumRefreshInterval { get; init; }
        = TimeSpan.FromMinutes(3);
}
