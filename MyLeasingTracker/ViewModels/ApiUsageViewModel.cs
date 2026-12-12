
using System.ComponentModel;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Services.ApiUsage;

namespace MyLeasingTracker.ViewModels;

public sealed class ApiUsageViewModel : INotifyPropertyChanged
{
    private readonly ApiUsageSettings _settings;
    private readonly TimeProvider _timeProvider;

    private ApiUsageState _state = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public ApiUsageViewModel(
        ApiUsageSettings settings,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _settings = settings;
        _timeProvider = timeProvider;
    }

    public int DailyRequests => _state.DailyRequests;

    public int MonthlyRequests => _state.MonthlyRequests;

    public int MaxDailyRequests => _settings.MaxRequestsPerDay;

    public int MaxMonthlyRequests => _settings.MaxRequestsPerMonth;

    public int RemainingDailyRequests =>
        Math.Max(0, MaxDailyRequests - DailyRequests);

    public int RemainingMonthlyRequests =>
        Math.Max(0, MaxMonthlyRequests - MonthlyRequests);

    public double DailyUsagePercent =>
        CalculateUsagePercent(DailyRequests, MaxDailyRequests);

    public double MonthlyUsagePercent =>
        CalculateUsagePercent(MonthlyRequests, MaxMonthlyRequests);

    public DateTimeOffset? LastRefreshUtc =>
        _state.LastRefreshUtc;

    public DateTimeOffset? LastRefreshLocal =>
        LastRefreshUtc?.ToLocalTime();

    public string LastRefreshDisplay =>
        LastRefreshLocal?.ToString("dd.MM.yyyy HH:mm:ss")
        ?? "Noch keiner";

    public TimeSpan RemainingCooldown
    {
        get
        {
            if (LastRefreshUtc is not { } lastRefresh)
            {
                return TimeSpan.Zero;
            }

            var nextRefresh =
                lastRefresh + _settings.MinimumRefreshInterval;

            var remaining =
                nextRefresh - _timeProvider.GetUtcNow();

            return remaining > TimeSpan.Zero
                ? remaining
                : TimeSpan.Zero;
        }
    }

    public ApiUsageSettings Settings => _settings;
    public ApiCostEstimate Cost => ApiCostCalculator.Calculate(MonthlyRequests, _settings);
    public bool CostBlocked => ApiCostCalculator.Calculate((long)MonthlyRequests + 1, _settings).NetCost > _settings.MaxMonthlyNetCost;
    public double CreditPercent => _settings.MonthlyCredit == 0 ? 0 : (double)(Cost.CreditUsed / _settings.MonthlyCredit * 100m);
    public string CostStatus => CostBlocked ? "Kostenbudget erreicht – weitere Anfragen gesperrt" : "Kostenbudget verfügbar";
    public bool CanRefresh =>
        !CostBlocked &&
        RemainingDailyRequests > 0 &&
        RemainingMonthlyRequests > 0 &&
        RemainingCooldown == TimeSpan.Zero;


    public void Update(ApiUsageState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        _state = state;

        Notify(nameof(DailyRequests));
        Notify(nameof(MonthlyRequests));
        Notify(nameof(Cost));
        Notify(nameof(CreditPercent));
        Notify(nameof(CostBlocked));
        Notify(nameof(CostStatus));

        Notify(nameof(MaxDailyRequests));
        Notify(nameof(MaxMonthlyRequests));

        Notify(nameof(RemainingDailyRequests));
        Notify(nameof(RemainingMonthlyRequests));

        Notify(nameof(DailyUsagePercent));
        Notify(nameof(MonthlyUsagePercent));

        Notify(nameof(LastRefreshUtc));
        Notify(nameof(LastRefreshLocal));
        Notify(nameof(LastRefreshDisplay));

        RefreshTime();
    }


    public void RefreshTime()
    {
        Notify(nameof(RemainingCooldown));
        Notify(nameof(CanRefresh));
    }

    private static double CalculateUsagePercent(
        int requests,
        int maximum)
    {
        if (maximum <= 0)
        {
            return 100;
        }

        return Math.Clamp(
            requests * 100.0 / maximum,
            0.0,
            100.0);
    }

    private void Notify(string propertyName)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
    }
}
