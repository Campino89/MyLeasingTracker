
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Globalization;

using MyLeasingTracker.Commands;
using MyLeasingTracker.Configuration;
using MyLeasingTracker.Models;
using MyLeasingTracker.Services.Leasing;
using MyLeasingTracker.Core.Interfaces;

namespace MyLeasingTracker.ViewModels;

public partial class TrackerViewModel : INotifyPropertyChanged
{
    private readonly Settings _data;
    private readonly ITeslaClient _api;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IForecastSettingsRepository _forecastRepository;
    private readonly TimeProvider _timeProvider;
    private DateTime Today => _timeProvider.GetLocalNow().Date;

    private bool _syncing;
    private bool _apiUsageAvailable;

    private double _km;
    private string _date;
    private string _summary = "Noch keine Messung gespeichert.";
    private string _status = "Manueller Modus";

    public event PropertyChangedEventHandler? PropertyChanged;

    #region Commands

    public ICommand SaveCommand { get; }
    public ICommand LoginCommand { get; }
    public ICommand ReLoginCommand { get; }
    public ICommand DisconnectCommand { get; }

    public bool HasTeslaAuthorization { get; private set; }
    public bool NeedsTeslaAuthorization => !HasTeslaAuthorization;
    public string TeslaAuthorizationStatus => HasTeslaAuthorization
        ? "Tesla-Anmeldung lokal gespeichert"
        : "Keine verwendbare lokale Tesla-Anmeldung";
    public ICommand RefreshCommand { get; }
    public ICommand SettingsCommand { get; }

    #endregion

    #region Leasing Properties

    public string Start
    {
        get => _data.Start;
        set => _data.Start = value;
    }

    public int Months
    {
        get => _data.Months;
        set => _data.Months = value;
    }

    public double Annual
    {
        get => _data.Annual;
        set => _data.Annual = value;
    }

    public double Initial
    {
        get => _data.Initial;
        set => _data.Initial = value;
    }

    public double Km
    {
        get => _km;
        set
        {
            _km = value;
            Notify();
        }
    }

    public string Date
    {
        get => _date;
        set
        {
            _date = value;
            Notify();
        }
    }

    public string Summary
    {
        get => _summary;
        set
        {
            _summary = value;
            Notify();
        }
    }

    public ObservableCollection<Reading> History { get; }

    public MileageChartViewModel MileageChart { get; } = new();

    #endregion

    #region Leasing Dashboard Properties

    public double TargetKm { get; private set; }

    public double DrivenKm { get; private set; }

    public double KilometerBuffer { get; private set; }

    public double RemainingKm { get; private set; }

    public double? ForecastKm { get; private set; }

    public double? MonthlyAvailableKm { get; private set; }

    public double TotalAllowedKm =>
        Annual * Months / 12.0;

    public double BudgetUsagePercent =>
        TotalAllowedKm > 0
            ? DrivenKm / TotalAllowedKm * 100
            : 0;

    public bool IsWithinBudget =>
        KilometerBuffer >= 0;

    public bool HasCalculation { get; private set; }

    public string BudgetStatus =>
        !HasCalculation
            ? "Noch keine Berechnung"
            : IsWithinBudget
                ? "Innerhalb des Solls"
                : "Über dem Soll";

    #endregion

    #region Tesla Configuration

    public string ClientId
    {
        get => _data.ClientId;
        set => _data.ClientId = value;
    }

    public string VehicleId
    {
        get => _data.VehicleId;
        set => _data.VehicleId = value;
    }

    public string Secret { get; set; } = string.Empty;

    #endregion

    #region Vehicle Status

    public DateTimeOffset? LastSuccessfulRefreshUtc =>
        _data.LastSuccessfulRefreshUtc;

    public string LastSuccessfulRefreshDisplay =>
        LastSuccessfulRefreshUtc?.ToLocalTime()
            .ToString("dd.MM.yyyy HH:mm:ss")
        ?? "Noch keine erfolgreiche Aktualisierung";

    public int? LastBatteryLevel =>
        _data.LastBatteryLevel;

    public string BatteryDisplay =>
        LastBatteryLevel is int battery
            ? $"{battery} %"
            : "Nicht verfügbar";

    public string VehicleDataAge
    {
        get
        {
            if (LastSuccessfulRefreshUtc is not { } lastRefresh)
            {
                return "Unbekannt";
            }

            var age = _timeProvider.GetUtcNow() - lastRefresh;

            if (age.TotalMinutes < 1)
            {
                return "Gerade aktualisiert";
            }

            if (age.TotalHours < 1)
            {
                var minutes = (int)age.TotalMinutes;

                return minutes == 1
                    ? "Vor einer Minute"
                    : $"Vor {minutes} Minuten";
            }

            if (age.TotalDays < 1)
            {
                var hours = (int)age.TotalHours;

                return hours == 1
                    ? "Vor einer Stunde"
                    : $"Vor {hours} Stunden";
            }

            var days = (int)age.TotalDays;

            return days == 1
                ? "Vor einem Tag"
                : $"Vor {days} Tagen";
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            _status = value;
            Notify();
        }
    }

    #endregion

    #region API Usage Properties

    public ApiUsageViewModel ApiUsage { get; }

    public bool ApiUsageAvailable
    {
        get => _apiUsageAvailable;
        private set
        {
            _apiUsageAvailable = value;
            Notify();
        }
    }

    #endregion

    #region Constructor

    public TrackerViewModel(ITeslaClient api, ISettingsRepository settingsRepository,
        IForecastSettingsRepository forecastRepository, TimeProvider timeProvider)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _settingsRepository = settingsRepository ?? throw new ArgumentNullException(nameof(settingsRepository));
        _forecastRepository = forecastRepository ?? throw new ArgumentNullException(nameof(forecastRepository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _date = Today.ToString("yyyy-MM-dd");

        _data = LoadSettings();

        History = new ObservableCollection<Reading>(
            _data.History.OrderByDescending(x => x.Date));

        ApiUsage = new ApiUsageViewModel(
            _api.UsageSettings,
            _timeProvider);

        SaveCommand = new ActionCommand(
            () => Run(SaveReading),
            () => !_syncing);

        SettingsCommand = new ActionCommand(
            () => Run(SaveSettings),
            () => !_syncing);

        LoginCommand = new ActionCommand(
            () => Sync(LoginAsync),
            () => !_syncing && !HasTeslaAuthorization);

        ReLoginCommand = new ActionCommand(
            () => Sync(LoginAsync),
            () => !_syncing && HasTeslaAuthorization);

        DisconnectCommand = new ActionCommand(
            () => Sync(() => { DisconnectTesla(); return Task.CompletedTask; }),
            () => !_syncing);

        RefreshCommand = new ActionCommand(
            () => Sync(RefreshAsync),
            () => !_syncing &&
                  HasTeslaAuthorization &&
                  ApiUsageAvailable &&
                  ApiUsage.CanRefresh);

        UpdateTeslaAuthorization();
        InitializeForecast();
        RestoreLastReading();
        Try(UpdateMileageChart);
        UpdateForecast();

        UpdateApiUsage();
    }

    #endregion

    #region Settings and Persistence

    private Settings LoadSettings()
    {
        try
        {
            return _settingsRepository.Load();
        }
        catch
        {
            Status = "Einstellungen konnten nicht geladen werden.";

            return new Settings();
        }
    }

    private void SaveSettings()
    {
        StoreSecretIfAvailable();

        Persist();

        Status = "Einstellungen gespeichert.";
        Try(UpdateMileageChart);
        UpdateForecast();
    }

    private void Persist()
    {
        _data.History = History.ToList();

        _settingsRepository.Save(_data);
    }

    private void StoreSecretIfAvailable()
    {
        if (!string.IsNullOrWhiteSpace(Secret))
        {
            _api.StoreSecret(Secret);
        }
    }

    #endregion

    #region Reading Management

    private void RestoreLastReading()
    {
        if (History.FirstOrDefault() is not { } reading)
        {
            return;
        }

        Km = reading.Km;
        Date = reading.Date.ToString("yyyy-MM-dd");

        Try(Calculate);
    }

    private void SaveReading()
    {
        Calculate();

        var date = Parse(Date);

        History.Insert(0, new Reading(date, Km));

        Persist();

        Status = "Messung gespeichert.";
        Try(UpdateMileageChart);
        UpdateForecast();
    }

    #endregion

    #region Tesla Communication

    private void UpdateTeslaAuthorization()
    {
        HasTeslaAuthorization = _api.HasStoredAuthorization();
        Notify(nameof(HasTeslaAuthorization));
        Notify(nameof(NeedsTeslaAuthorization));
        Notify(nameof(TeslaAuthorizationStatus));
    }

    private void DisconnectTesla()
    {
        _api.Disconnect();
        Status = "Lokale Tesla-Verbindung getrennt. Historie bleibt erhalten.";
    }

    private async Task LoginAsync()
    {
        StoreSecretIfAvailable();

        await _api.Login(ClientId);

        Persist();

        Status = "Tesla-Anmeldung erfolgreich.";
    }

    private async Task RefreshAsync()
    {
        var result = await _api.Read(ClientId, VehicleId);

        Km = result.Km;
        Date = Today.ToString("yyyy-MM-dd");

        Calculate();

        History.Insert(
            0,
            new Reading(Today, Km));

        _data.LastSuccessfulRefreshUtc = _timeProvider.GetUtcNow();
        _data.LastBatteryLevel = result.Battery;

        Persist();

        Notify(nameof(LastSuccessfulRefreshUtc));
        Notify(nameof(LastSuccessfulRefreshDisplay));
        Notify(nameof(LastBatteryLevel));
        Notify(nameof(BatteryDisplay));
        Notify(nameof(VehicleDataAge));

        Status = $"Tesla aktualisiert · Akku {result.Battery}%";
        Try(UpdateMileageChart);
        UpdateForecast();
    }

    #endregion

    #region API Usage Management

    public void UpdateApiUsage()
    {
        try
        {
            ApiUsage.Update(_api.GetApiUsage());
            if (_forecastDate != Today) UpdateForecast();

            ApiUsageAvailable = true;
        }
        catch (Exception exception)
        {
            ApiUsageAvailable = false;

            Status = $"API-Kostenkontrolle: {exception.Message}";
        }
        finally
        {
            Notify(nameof(VehicleDataAge));

            RaiseCommandsCanExecuteChanged();
        }
    }

    public void RefreshApiUsageTime()
    {
        ApiUsage.RefreshTime();
        if (_forecastDate != Today) UpdateForecast();

        Notify(nameof(VehicleDataAge));

        RaiseCommandsCanExecuteChanged();
    }

    private void RaiseCommandsCanExecuteChanged()
    {
        (SaveForecastPriceCommand as ActionCommand)?.RaiseCanExecuteChanged();
        (SaveCommand as ActionCommand)?
            .RaiseCanExecuteChanged();

        (SettingsCommand as ActionCommand)?
            .RaiseCanExecuteChanged();

        (LoginCommand as ActionCommand)?
            .RaiseCanExecuteChanged();

        (ReLoginCommand as ActionCommand)?.RaiseCanExecuteChanged();
        (DisconnectCommand as ActionCommand)?.RaiseCanExecuteChanged();

        (RefreshCommand as ActionCommand)?
            .RaiseCanExecuteChanged();
    }

    #endregion

    private void UpdateMileageChart()
    {
        MileageChart.Update(Parse(Start), Months, Annual, Initial, History);
    }

    #region Leasing Calculation

    private static DateTime Parse(string value)
    {
        return DateTime.ParseExact(
            value,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture);
    }

    private void Calculate()
    {
        var result = Lease.Calculate(
            Parse(Start),
            Months,
            Annual,
            Initial,
            Km,
            Parse(Date));

        TargetKm = result.Target;
        DrivenKm = Km - Initial;
        KilometerBuffer = TargetKm - DrivenKm;
        RemainingKm = result.Remaining;
        ForecastKm = result.Forecast;
        MonthlyAvailableKm = result.Monthly;

        HasCalculation = true;

        Summary =
            $"Soll: {TargetKm:N0} km   |   " +
            $"Ist: {DrivenKm:N0} km\n" +
            $"Abweichung: {-KilometerBuffer:N0} km\n" +
            $"Restbudget: {RemainingKm:N0} km\n" +
            $"Prognose: {ForecastKm:N0} km   |   " +
            $"Monatlich verfügbar: {MonthlyAvailableKm:N0} km";

        Notify(nameof(TargetKm));
        Notify(nameof(DrivenKm));
        Notify(nameof(KilometerBuffer));
        Notify(nameof(RemainingKm));
        Notify(nameof(ForecastKm));
        Notify(nameof(MonthlyAvailableKm));
        Notify(nameof(TotalAllowedKm));
        Notify(nameof(BudgetUsagePercent));
        Notify(nameof(IsWithinBudget));
        Notify(nameof(HasCalculation));
        Notify(nameof(BudgetStatus));
    }

    #endregion

    #region Command Execution

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            Status = exception.Message;
        }
    }

    private Task Run(Action action)
    {
        Try(action);

        return Task.CompletedTask;
    }

    private async Task Sync(Func<Task> action)
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;

        RaiseCommandsCanExecuteChanged();

        try
        {
            Status = "Bitte warten …";

            await action();
        }
        catch (Exception exception)
        {
            Status = exception.Message;
        }
        finally
        {
            _syncing = false;

            UpdateTeslaAuthorization();
            UpdateApiUsage();
        }
    }

    #endregion

    #region Property Changed

    private void Notify(
        [CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
    }

    #endregion
}
