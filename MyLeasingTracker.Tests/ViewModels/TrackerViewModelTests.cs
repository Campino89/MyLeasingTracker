using Moq;
using NUnit.Framework;

using MyLeasingTracker.Configuration;
using MyLeasingTracker.Core.Interfaces;
using MyLeasingTracker.Models;
using MyLeasingTracker.Services.ApiUsage;
using MyLeasingTracker.ViewModels;

namespace MyLeasingTracker.Tests.ViewModels;

[TestFixture]
public class TrackerViewModelTests
{
    private Mock<ITeslaClient> _teslaClient = null!;
    private Mock<ISettingsRepository> _settingsRepository = null!;
    private Mock<IForecastSettingsRepository> _forecastRepository = null!;

    private Settings _settings = null!;
    private ApiUsageSettings _apiUsageSettings = null!;
    private ApiUsageState _apiUsageState = null!;
    private TestTimeProvider _timeProvider = null!;

    #region Setup

    [SetUp]
    public void SetUp()
    {
        _teslaClient = new Mock<ITeslaClient>();
        _settingsRepository = new Mock<ISettingsRepository>();
        _forecastRepository = new Mock<IForecastSettingsRepository>();

        _timeProvider = new TestTimeProvider(
            new DateTimeOffset(
                2026, 12, 12, 12, 0, 0,
                TimeSpan.Zero));

        _settings = new Settings
        {
            Start = "2026-03-24",
            Months = 48,
            Annual = 15000,
            Initial = 0,
            ClientId = "test-client-id",
            VehicleId = "test-vehicle-id"
        };

        _apiUsageSettings = new ApiUsageSettings
        {
            MaxRequestsPerDay = 5,
            MaxRequestsPerMonth = 50,
            MinimumRefreshInterval = TimeSpan.FromMinutes(15)
        };

        _apiUsageState = new ApiUsageState
        {
            CurrentDay = new DateOnly(2026, 12, 12),
            CurrentYear = 2026,
            CurrentMonth = 12,
            DailyRequests = 0,
            MonthlyRequests = 0
        };

        _settingsRepository
            .Setup(x => x.Load())
            .Returns(_settings);

        _forecastRepository
            .Setup(x => x.LoadPrice())
            .Returns((decimal?)null);

        _teslaClient
            .SetupGet(x => x.UsageSettings)
            .Returns(_apiUsageSettings);

        _teslaClient
            .Setup(x => x.GetApiUsage())
            .Returns(_apiUsageState);

        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(false);
    }

    private TrackerViewModel CreateViewModel()
    {
        return new TrackerViewModel(
            _teslaClient.Object,
            _settingsRepository.Object,
            _forecastRepository.Object,
            _timeProvider);
    }

    #endregion

    #region Initialization

    [Test]
    public void Constructor_LoadsSettings()
    {
        var viewModel = CreateViewModel();

        _settingsRepository.Verify(
            x => x.Load(),
            Times.Once);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Start,
                Is.EqualTo("2026-03-24"));

            Assert.That(viewModel.Months,
                Is.EqualTo(48));

            Assert.That(viewModel.Annual,
                Is.EqualTo(15000));

            Assert.That(viewModel.TotalAllowedKm,
                Is.EqualTo(60000));
        });
    }

    [Test]
    public void Constructor_UsesInjectedDate()
    {
        var viewModel = CreateViewModel();

        Assert.That(
            viewModel.Date,
            Is.EqualTo("2026-12-12"));
    }

    [Test]
    public void Constructor_DoesNotRequestVehicleData()
    {
        CreateViewModel();

        _teslaClient.Verify(
            x => x.Read(
                It.IsAny<string>(),
                It.IsAny<string>()),
            Times.Never);

        _teslaClient.Verify(
            x => x.Login(It.IsAny<string>()),
            Times.Never);
    }

    [Test]
    public void Constructor_RestoresLatestReading()
    {
        _settings.History.Add(
            new Reading(new DateTime(2026, 12, 1), 9000));

        _settings.History.Add(
            new Reading(new DateTime(2026, 12, 10), 9500));

        var viewModel = CreateViewModel();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Km,
                Is.EqualTo(9500));

            Assert.That(viewModel.Date,
                Is.EqualTo("2026-12-10"));

            Assert.That(viewModel.HasCalculation,
                Is.True);

            Assert.That(viewModel.History.Count,
                Is.EqualTo(2));

            Assert.That(viewModel.RemainingKm,
                Is.EqualTo(50500));
        });
    }

    #endregion

    #region Authorization

    [Test]
    public void MissingAuthorization_DisablesRefresh()
    {
        var viewModel = CreateViewModel();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.HasTeslaAuthorization,
                Is.False);

            Assert.That(viewModel.NeedsTeslaAuthorization,
                Is.True);

            Assert.That(viewModel.RefreshCommand.CanExecute(null),
                Is.False);

            Assert.That(viewModel.LoginCommand.CanExecute(null),
                Is.True);
        });
    }

    [Test]
    public void ExistingAuthorization_EnablesRefresh()
    {
        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(true);

        var viewModel = CreateViewModel();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.HasTeslaAuthorization,
                Is.True);

            Assert.That(viewModel.NeedsTeslaAuthorization,
                Is.False);

            Assert.That(viewModel.RefreshCommand.CanExecute(null),
                Is.True);

            Assert.That(viewModel.LoginCommand.CanExecute(null),
                Is.False);

            Assert.That(viewModel.ReLoginCommand.CanExecute(null),
                Is.True);
        });
    }

    [Test]
    public void Disconnect_RemovesAuthorization()
    {
        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(true);

        _teslaClient
            .Setup(x => x.Disconnect())
            .Callback(() =>
            {
                _teslaClient
                    .Setup(x => x.HasStoredAuthorization())
                    .Returns(false);
            });

        var viewModel = CreateViewModel();

        viewModel.DisconnectCommand.Execute(null);

        _teslaClient.Verify(
            x => x.Disconnect(),
            Times.Once);

        Assert.That(
            viewModel.HasTeslaAuthorization,
            Is.False);

        Assert.That(
            viewModel.RefreshCommand.CanExecute(null),
            Is.False);
    }

    #endregion

    #region API Usage

    [Test]
    public void DailyLimitReached_DisablesRefresh()
    {
        _apiUsageState.DailyRequests = 5;

        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(true);

        var viewModel = CreateViewModel();

        Assert.That(
            viewModel.RefreshCommand.CanExecute(null),
            Is.False);
    }

    [Test]
    public void MonthlyLimitReached_DisablesRefresh()
    {
        _apiUsageState.MonthlyRequests = 50;

        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(true);

        var viewModel = CreateViewModel();

        Assert.That(
            viewModel.RefreshCommand.CanExecute(null),
            Is.False);
    }

    [Test]
    public void CooldownActive_DisablesRefresh()
    {
        _apiUsageState.LastRefreshUtc =
            _timeProvider.GetUtcNow().AddMinutes(-5);

        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(true);

        var viewModel = CreateViewModel();

        Assert.That(
            viewModel.RefreshCommand.CanExecute(null),
            Is.False);
    }

    [Test]
    public void ApiUsageUnavailable_DisablesRefresh()
    {
        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(true);

        _teslaClient
            .Setup(x => x.GetApiUsage())
            .Throws(new InvalidOperationException(
                "API-Status nicht verfügbar"));

        var viewModel = CreateViewModel();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.ApiUsageAvailable,
                Is.False);

            Assert.That(viewModel.RefreshCommand.CanExecute(null),
                Is.False);
        });
    }

    #endregion

    #region Settings and Readings

    [Test]
    public void SaveSettings_PersistsSettings()
    {
        var viewModel = CreateViewModel();

        viewModel.Annual = 20000;

        viewModel.SettingsCommand.Execute(null);

        _settingsRepository.Verify(
            x => x.Save(
                It.Is<Settings>(s => s.Annual == 20000)),
            Times.Once);
    }

    [Test]
    public void SaveReading_AddsReadingToHistory()
    {
        var viewModel = CreateViewModel();

        viewModel.Km = 9500;
        viewModel.Date = "2026-12-12";

        viewModel.SaveCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.History.Count,
                Is.EqualTo(1));

            Assert.That(viewModel.History[0].Km,
                Is.EqualTo(9500));

            Assert.That(viewModel.RemainingKm,
                Is.EqualTo(50500));

            Assert.That(viewModel.HasCalculation,
                Is.True);
        });

        _settingsRepository.Verify(
            x => x.Save(It.IsAny<Settings>()),
            Times.Once);
    }

    [Test]
    public void SaveReading_InvalidMileage_DoesNotPersist()
    {
        var viewModel = CreateViewModel();

        viewModel.Km = -100;
        viewModel.Date = "2026-12-12";

        viewModel.SaveCommand.Execute(null);

        Assert.That(viewModel.History, Is.Empty);

        _settingsRepository.Verify(
            x => x.Save(It.IsAny<Settings>()),
            Times.Never);
    }

    [Test]
    public void SaveReading_InvalidDate_DoesNotPersist()
    {
        var viewModel = CreateViewModel();

        viewModel.Km = 9500;
        viewModel.Date = "ungueltig";

        viewModel.SaveCommand.Execute(null);

        Assert.That(viewModel.History, Is.Empty);

        _settingsRepository.Verify(
            x => x.Save(It.IsAny<Settings>()),
            Times.Never);
    }

    #endregion

    #region Tesla Refresh

    [Test]
    public void Refresh_UpdatesMileageAndBattery()
    {
        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(true);

        _teslaClient
            .Setup(x => x.Read(
                _settings.ClientId,
                _settings.VehicleId))
            .ReturnsAsync((9600.0, 75));

        var viewModel = CreateViewModel();

        viewModel.RefreshCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Km,
                Is.EqualTo(9600));

            Assert.That(viewModel.LastBatteryLevel,
                Is.EqualTo(75));

            Assert.That(viewModel.LastSuccessfulRefreshUtc,
                Is.EqualTo(_timeProvider.GetUtcNow()));

            Assert.That(viewModel.History.Count,
                Is.EqualTo(1));

            Assert.That(viewModel.RemainingKm,
                Is.EqualTo(50400));
        });

        _teslaClient.Verify(
            x => x.Read(
                _settings.ClientId,
                _settings.VehicleId),
            Times.Once);

        _settingsRepository.Verify(
            x => x.Save(It.IsAny<Settings>()),
            Times.Once);
    }

    [Test]
    public void Refresh_FailedRequest_DoesNotPersist()
    {
        _teslaClient
            .Setup(x => x.HasStoredAuthorization())
            .Returns(true);

        _teslaClient
            .Setup(x => x.Read(
                It.IsAny<string>(),
                It.IsAny<string>()))
            .ThrowsAsync(new InvalidOperationException(
                "Fahrzeug im Schlafmodus"));

        var viewModel = CreateViewModel();

        viewModel.RefreshCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.History,
                Is.Empty);

            Assert.That(viewModel.LastSuccessfulRefreshUtc,
                Is.Null);

            Assert.That(viewModel.Status,
                Does.Contain("Fahrzeug im Schlafmodus"));
        });

        _settingsRepository.Verify(
            x => x.Save(It.IsAny<Settings>()),
            Times.Never);
    }

    #endregion

    #region Forecast

    [Test]
    public void Constructor_LoadsForecastPrice()
    {
        _forecastRepository
            .Setup(x => x.LoadPrice())
            .Returns(0.15m);

        var viewModel = CreateViewModel();

        Assert.That(
            viewModel.ForecastPriceInput,
            Is.EqualTo("0,15"));
    }

    [Test]
    public void SaveForecastPrice_PersistsPrice()
    {
        var viewModel = CreateViewModel();

        viewModel.ForecastPriceInput = "0,20";

        viewModel.SaveForecastPriceCommand.Execute(null);

        _forecastRepository.Verify(
            x => x.SavePrice(0.20m),
            Times.Once);
    }

    [Test]
    public void SaveForecastPrice_InvalidPrice_DoesNotPersist()
    {
        var viewModel = CreateViewModel();

        viewModel.ForecastPriceInput = "-0,20";

        viewModel.SaveForecastPriceCommand.Execute(null);

        _forecastRepository.Verify(
            x => x.SavePrice(It.IsAny<decimal?>()),
            Times.Never);
    }

    [Test]
    public void SaveForecastPrice_EmptyPrice_ClearsPrice()
    {
        var viewModel = CreateViewModel();

        viewModel.ForecastPriceInput = string.Empty;

        viewModel.SaveForecastPriceCommand.Execute(null);

        _forecastRepository.Verify(
            x => x.SavePrice(null),
            Times.Once);
    }

    #endregion

    #region Test Infrastructure

    private sealed class TestTimeProvider(
        DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return utcNow;
        }

        public override TimeZoneInfo LocalTimeZone
            => TimeZoneInfo.Utc;
    }

    #endregion
}