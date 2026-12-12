
using System;
using System.IO;
using System.Text.Json;

using MyLeasingTracker.Configuration;

namespace MyLeasingTracker.Services.ApiUsage;

public sealed class ApiUsageGuard
{
    private static readonly object SyncRoot = new();

    private readonly string _filePath;
    private readonly ApiUsageSettings _settings;
    private readonly TimeProvider _timeProvider;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public ApiUsageGuard(
        string folder,
        ApiUsageSettings settings,
        TimeProvider timeProvider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(timeProvider);

        ValidateSettings(settings);

        _settings = settings;
        _timeProvider = timeProvider;

        Directory.CreateDirectory(folder);

        _filePath = Path.Combine(folder, "api-usage.json");
    }

    #region Public Methods

    public void BeginRefresh()
    {
        lock (SyncRoot)
        {
            var now = _timeProvider.GetUtcNow();
            var state = LoadState();

            ResetCountersIfRequired(state, now);

            if (state.LastRefreshUtc.HasValue)
            {
                var elapsed = now - state.LastRefreshUtc.Value;

                if (elapsed < _settings.MinimumRefreshInterval)
                {
                    var remaining =
                        _settings.MinimumRefreshInterval - elapsed;

                    throw new InvalidOperationException(
                        "Eine erneute Tesla-Aktualisierung ist erst in " +
                        $"{Math.Ceiling(remaining.TotalMinutes)} Minuten möglich.");
                }
            }

            ValidateRequestLimits(state);

            state.LastRefreshUtc = now;

            SaveState(state);
        }
    }

    public void RegisterRequest()
    {
        lock (SyncRoot)
        {
            var now = _timeProvider.GetUtcNow();
            var state = LoadState();

            ResetCountersIfRequired(state, now);
            ValidateRequestLimits(state);

            state.DailyRequests++;
            state.MonthlyRequests++;

            SaveState(state);
        }
    }

    public ApiUsageState GetState()
    {
        lock (SyncRoot)
        {
            var now = _timeProvider.GetUtcNow();
            var state = LoadState();

            ResetCountersIfRequired(state, now);

            return state;
        }
    }

    #endregion

    #region Validation

    private static void ValidateSettings(
        ApiUsageSettings settings)
    {
        ApiCostCalculator.Calculate(0, settings);
        if (settings.MaxRequestsPerDay <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.MaxRequestsPerDay));
        }

        if (settings.MaxRequestsPerMonth <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.MaxRequestsPerMonth));
        }

        if (settings.MinimumRefreshInterval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings.MinimumRefreshInterval));
        }
    }

    private void ValidateRequestLimits(ApiUsageState state)
    {
        if (ApiCostCalculator.Calculate((long)state.MonthlyRequests + 1, _settings).NetCost > _settings.MaxMonthlyNetCost)
            throw new InvalidOperationException("Das lokale monatliche Tesla-API-Kostenbudget würde überschritten.");

        if (state.DailyRequests >= _settings.MaxRequestsPerDay)
        {
            throw new InvalidOperationException(
                "Das tägliche Tesla-API-Limit wurde erreicht " +
                $"({state.DailyRequests}/{_settings.MaxRequestsPerDay}).");
        }

        if (state.MonthlyRequests >= _settings.MaxRequestsPerMonth)
        {
            throw new InvalidOperationException(
                "Das monatliche Tesla-API-Limit wurde erreicht " +
                $"({state.MonthlyRequests}/{_settings.MaxRequestsPerMonth}).");
        }
    }

    private static void ValidateState(ApiUsageState state)
    {
        if (state.DailyRequests < 0 ||
            state.MonthlyRequests < 0 ||
            state.DailyRequests > state.MonthlyRequests ||
            state.CurrentMonth is < 1 or > 12 ||
            state.CurrentYear is < 1 or > 9999 ||
            state.CurrentDay.Year != state.CurrentYear ||
            state.CurrentDay.Month != state.CurrentMonth)
        {
            throw new InvalidOperationException(
                "Die gespeicherten API-Nutzungsdaten sind ungültig. " +
                "Weitere Tesla-Abfragen wurden gesperrt.");
        }
    }

    #endregion

    #region Counter Management

    private static void ResetCountersIfRequired(
        ApiUsageState state,
        DateTimeOffset now)
    {
        var currentDay = DateOnly.FromDateTime(now.UtcDateTime);

        var monthChanged =
            state.CurrentYear != currentDay.Year ||
            state.CurrentMonth != currentDay.Month;

        if (monthChanged)
        {
            state.MonthlyRequests = 0;
            state.DailyRequests = 0;

            state.CurrentYear = currentDay.Year;
            state.CurrentMonth = currentDay.Month;
        }

        if (state.CurrentDay != currentDay)
        {
            state.DailyRequests = 0;
            state.CurrentDay = currentDay;
        }
    }

    private ApiUsageState CreateInitialState()
    {
        var now = _timeProvider.GetUtcNow();
        var currentDay = DateOnly.FromDateTime(now.UtcDateTime);

        return new ApiUsageState
        {
            CurrentDay = currentDay,
            CurrentYear = currentDay.Year,
            CurrentMonth = currentDay.Month,
            DailyRequests = 0,
            MonthlyRequests = 0,
            LastRefreshUtc = null
        };
    }

    #endregion

    #region Persistence

    private ApiUsageState LoadState()
    {
        if (!File.Exists(_filePath))
        {
            return CreateInitialState();
        }

        try
        {
            var json = File.ReadAllText(_filePath);

            var state = JsonSerializer.Deserialize<ApiUsageState>(json)
                ?? throw new InvalidOperationException(
                    "API-Nutzungsdaten konnten nicht geladen werden.");

            ValidateState(state);

            return state;
        }
        catch (Exception exception) when (
            exception is JsonException or
            IOException or
            UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                "Die API-Nutzungsdatei konnte nicht gelesen werden. " +
                "Weitere Tesla-Abfragen wurden gesperrt.",
                exception);
        }
    }

    private void SaveState(ApiUsageState state)
    {
        var temporaryPath = _filePath + ".tmp";

        try
        {
            var json = JsonSerializer.Serialize(
                state,
                JsonOptions);

            File.WriteAllText(temporaryPath, json);

            File.Move(
                temporaryPath,
                _filePath,
                overwrite: true);
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                "Die API-Nutzungsdaten konnten nicht gespeichert werden. " +
                "Weitere Tesla-Abfragen wurden gesperrt.",
                exception);
        }
    }

    #endregion
}
