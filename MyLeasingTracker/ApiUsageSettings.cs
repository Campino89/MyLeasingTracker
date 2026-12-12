using System;

namespace MyLeasingTracker;

public sealed class ApiUsageSettings
{
    public int MaxRequestsPerDay { get; init; } = 5;

    public int MaxRequestsPerMonth { get; init; } = 100;

    public TimeSpan MinimumRefreshInterval { get; init; }
        = TimeSpan.FromMinutes(15);
}
