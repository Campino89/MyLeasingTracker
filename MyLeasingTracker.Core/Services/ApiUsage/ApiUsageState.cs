using System;

namespace MyLeasingTracker.Services.ApiUsage;

public sealed class ApiUsageState
{
    public DateOnly CurrentDay { get; set; }

    public int CurrentYear { get; set; }

    public int CurrentMonth { get; set; }

    public int DailyRequests { get; set; }

    public int MonthlyRequests { get; set; }

    public DateTimeOffset? LastRefreshUtc { get; set; }
}
